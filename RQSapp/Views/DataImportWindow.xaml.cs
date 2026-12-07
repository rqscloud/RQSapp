using Microsoft.Win32;
using RQSapp.Resources.Languages;
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Xml;

namespace RQSapp.Views
{
    public partial class DataImportWindow : Window
    {
        private const int MaxPreviewRows = 1000; // Cap UI rendering to top 1000 rows for instant responsiveness
        private string _currentFilePath = string.Empty;
        private List<string[]> _rawCachedLines = null; // Cache parsed lines in-memory to prevent disk re-reads
        private DataTable _rawExtractedData = null;

        private readonly List<ComboBox> _factorComboBoxes = new List<ComboBox>();
        private readonly List<ComboBox> _categoryComboBoxes = new List<ComboBox>();
        private readonly string[] _categoryLabels = Array.Empty<string>();
        private readonly bool _categoriesAsColumns = true;

        public DataTable ExtractedData { get; private set; }
        public int RequiredDimensions { get; private set; } = 1;
        public bool IsCategoryMode { get; private set; } = false;

        private List<ComboBox> ActiveComboBoxes => IsCategoryMode ? _categoryComboBoxes : _factorComboBoxes;

        private static readonly string[] AllowedExtensions = { ".csv", ".xlsx" };

        public DataImportWindow() : this(1) { }

        // 1. Constructor base "By Columns" (100% sin cambios, oculta las pestañas)
        public DataImportWindow(int targetDimensions)
        {
            InitializeComponent();
            RequiredDimensions = targetDimensions > 0 ? targetDimensions : 1;
        }

        // 2. Constructor dual con control de orientación (true = Categorías como Columnas, false = como Filas)
        public DataImportWindow(int targetDimensions, bool categoriesAsColumns, params string[] categoryLabels)
            : this(targetDimensions)
        {
            _categoriesAsColumns = categoriesAsColumns;
            if (categoryLabels != null && categoryLabels.Length > 0)
            {
                _categoryLabels = categoryLabels;
                ModeTabBar.Visibility = Visibility.Visible;
            }
        }

        // 3. Atajo para modo dual por defecto (Categorías como Columnas)
        public DataImportWindow(int targetDimensions, params string[] categoryLabels)
            : this(targetDimensions, true, categoryLabels) { }

        private bool? ShowNotification(
            string title,
            string message1,
            NotificationType type,
            string? message2 = null,
            bool showCancelButton = false)
        {
            var ownerWindow = IsLoaded
                ? this
                : Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive)
                  ?? Application.Current?.MainWindow;

            var notifyWin = new NotificationWindow(title, message1, type, message2, null, showCancelButton)
            {
                Owner = ownerWindow
            };

            return notifyWin.ShowDialog();
        }

        #region File Extraction & Processing (Async & Streamed)

        private async void BtnBrowseFile_Click(object sender, RoutedEventArgs e)
        {
            var openFileDialog = new OpenFileDialog
            {
                Filter = "Supported Data Files (*.csv;*.xlsx)|*.csv;*.xlsx|CSV Files (*.csv)|*.csv|Excel Files (*.xlsx)|*.xlsx",
                Title = "Select Dataset to Import"
            };

            if (openFileDialog.ShowDialog() == true)
            {
                _currentFilePath = openFileDialog.FileName;
                _rawCachedLines = null; // Invalidate cache for new file
                await ProcessAndDisplayDataAsync(reloadFromDisk: true);
            }
        }

        private async Task ProcessAndDisplayDataAsync(bool reloadFromDisk = false)
        {
            if (string.IsNullOrEmpty(_currentFilePath) || !File.Exists(_currentFilePath))
                return;

            while (true)
            {
                try
                {
                    Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;
                    bool hasHeaders = ChkHasHeaders?.IsChecked ?? true;
                    bool isTranspose = ChkTranspose?.IsChecked == true;

                    // Verify the file isn't locked BEFORE entering Task.Run
                    if (reloadFromDisk || _rawCachedLines == null)
                    {
                        using (File.Open(_currentFilePath, FileMode.Open, FileAccess.Read, FileShare.Read)) { }
                    }

                    // 1. Run heavy parsing & transposition off the UI thread
                    _rawExtractedData = await Task.Run(() =>
                    {
                        if (reloadFromDisk || _rawCachedLines == null)
                        {
                            string extension = Path.GetExtension(_currentFilePath).ToLower();
                            _rawCachedLines = extension switch
                            {
                                ".csv" => ExtractLinesFromCsv(_currentFilePath),
                                ".xlsx" => ExtractLinesFromXlsx(_currentFilePath),
                                _ => throw new InvalidOperationException("Unsupported file format.")
                            };
                        }

                        DataTable dt = BuildDataTableFromCachedLines(_rawCachedLines, hasHeaders);

                        if (isTranspose && dt != null)
                        {
                            dt = TransposeDataTable(dt);
                        }

                        return dt;
                    });

                    // 2. Toggle drag & drop placeholder overlay based on whether valid rows were extracted
                    bool hasRows = _rawExtractedData != null && _rawExtractedData.Rows.Count > 0;
                    if (DropZoneOverlay != null)
                    {
                        DropZoneOverlay.Visibility = hasRows ? Visibility.Collapsed : Visibility.Visible;
                    }

                    // 3. Bind preview dataset capped for high performance
                    DataPreviewGrid.ItemsSource = CreatePreviewDataTable(_rawExtractedData, MaxPreviewRows)?.DefaultView;

                    GenerateFactorMappingUI();
                    GenerateCategoryMappingUI();
                    UpdateGridColumnVisuals();
                    UpdateStatusUI();

                    // 4. Empty / Zero-Row Dataset Guard
                    if (!hasRows)
                    {
                        ShowNotification(
                            LocalizedResourceHelper.GetString("Notif_DataImp_EmptyDataset_Title"),
                            LocalizedResourceHelper.GetString("Notif_DataImp_EmptyDataset_Msg1"),
                            NotificationType.Warning,
                            LocalizedResourceHelper.GetString("Notif_DataImp_EmptyDataset_Msg2"));
                    }

                    break; // Success — exit retry loop
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    Mouse.OverrideCursor = null;

                    string fileName = Path.GetFileName(_currentFilePath);
                    bool? userConfirmed = ShowNotification(
                        LocalizedResourceHelper.GetString("Notif_DataImp_FileInUse_Title"),
                        string.Format(LocalizedResourceHelper.GetString("Notif_DataImp_FileInUse_Msg1"), fileName),
                        NotificationType.Warning,
                        LocalizedResourceHelper.GetString("Notif_DataImp_FileInUse_Msg2"),
                        showCancelButton: true);

                    if (userConfirmed != true)
                    {
                        if (_rawExtractedData == null)
                            _currentFilePath = string.Empty;

                        return;
                    }
                }
                catch (Exception ex)
                {
                    if (_rawExtractedData == null)
                        _currentFilePath = string.Empty;

                    ShowNotification(
                        LocalizedResourceHelper.GetString("Notif_DataImp_Ex_ProcessData_Title"),
                        ex.Message,
                        NotificationType.Destructive);
                    return;
                }
                finally
                {
                    Mouse.OverrideCursor = null;
                }
            }
        }

        #endregion  

        #region Streamed CSV & XLSX Parsers

        private List<string[]> ExtractLinesFromCsv(string filePath)
        {
            var parsedLines = new List<string[]>();

            using (var reader = new StreamReader(filePath))
            {
                string firstLine = reader.ReadLine();
                if (firstLine == null) return parsedLines;

                char delimiter = DetectDelimiter(firstLine);

                // Parse first line
                parsedLines.Add(SplitLine(firstLine, delimiter));

                // Stream remaining lines line-by-line without loading entire file array into RAM
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (!string.IsNullOrWhiteSpace(line))
                    {
                        parsedLines.Add(SplitLine(line, delimiter));
                    }
                }
            }

            return parsedLines;
        }

        private string[] SplitLine(string line, char delimiter)
        {
            return line.Split(delimiter)
                       .Select(cell => cell.Trim('"', ' ', '\r', '\t'))
                       .ToArray();
        }

        private List<string[]> ExtractLinesFromXlsx(string filePath)
        {
            var parsedLines = new List<string[]>();
            var sharedStrings = new List<string>();

            using (ZipArchive archive = ZipFile.OpenRead(filePath))
            {
                var sharedStringsEntry = archive.GetEntry("xl/sharedStrings.xml");
                if (sharedStringsEntry != null)
                {
                    using (var stream = sharedStringsEntry.Open())
                    using (var reader = XmlReader.Create(stream))
                    {
                        while (reader.Read())
                        {
                            if (reader.NodeType == XmlNodeType.Element && reader.Name == "t")
                                sharedStrings.Add(reader.ReadElementContentAsString());
                        }
                    }
                }

                var sheetEntry = archive.GetEntry("xl/worksheets/sheet1.xml");
                if (sheetEntry == null) return parsedLines;

                using (var stream = sheetEntry.Open())
                using (var reader = XmlReader.Create(stream))
                {
                    List<string> currentRow = null;

                    while (reader.Read())
                    {
                        if (reader.NodeType == XmlNodeType.Element && reader.Name == "row")
                        {
                            currentRow = new List<string>();
                        }
                        else if (reader.NodeType == XmlNodeType.Element && reader.Name == "c")
                        {
                            string type = reader.GetAttribute("t");
                            string cellValue = string.Empty;

                            if (reader.ReadToDescendant("v"))
                            {
                                string val = reader.ReadElementContentAsString();
                                if (type == "s" && int.TryParse(val, out int stringIndex) && stringIndex < sharedStrings.Count)
                                    cellValue = sharedStrings[stringIndex];
                                else
                                    cellValue = val;
                            }
                            currentRow?.Add(cellValue);
                        }
                        else if (reader.NodeType == XmlNodeType.EndElement && reader.Name == "row" && currentRow != null)
                        {
                            parsedLines.Add(currentRow.ToArray());
                        }
                    }
                }
            }

            return parsedLines;
        }

        private DataTable BuildDataTableFromCachedLines(List<string[]> parsedLines, bool hasHeaders)
        {
            var dt = new DataTable();
            if (parsedLines == null || parsedLines.Count == 0) return dt;

            int maxColumnCount = parsedLines.Max(l => l.Length);
            if (maxColumnCount == 0) return dt;

            string[] headerCells = parsedLines[0];

            for (int i = 0; i < maxColumnCount; i++)
            {
                string colName = (hasHeaders && i < headerCells.Length && !string.IsNullOrWhiteSpace(headerCells[i]))
                    ? headerCells[i]
                    : $"Column_{i + 1}";

                while (dt.Columns.Contains(colName)) colName += "_1";
                dt.Columns.Add(colName, typeof(string));
            }

            int startRow = hasHeaders ? 1 : 0;
            for (int i = startRow; i < parsedLines.Count; i++)
            {
                string[] fields = parsedLines[i];
                DataRow dr = dt.NewRow();
                for (int j = 0; j < Math.Min(fields.Length, maxColumnCount); j++)
                {
                    dr[j] = fields[j];
                }
                dt.Rows.Add(dr);
            }

            return dt;
        }

        private DataTable CreatePreviewDataTable(DataTable source, int maxRows)
        {
            if (source == null || source.Rows.Count <= maxRows)
                return source;

            DataTable preview = source.Clone();
            for (int i = 0; i < maxRows; i++)
            {
                preview.ImportRow(source.Rows[i]);
            }
            return preview;
        }

        #endregion

        #region Transposition & Category Pivoting Logic

        private DataTable TransposeDataTable(DataTable input)
        {
            if (input == null || input.Columns.Count == 0 || input.Rows.Count == 0)
                return input;

            DataTable transposed = new DataTable();
            transposed.Columns.Add("Original_Header", typeof(string));

            for (int r = 0; r < input.Rows.Count; r++)
            {
                string colName = $"Row_{r + 1}";
                while (transposed.Columns.Contains(colName)) colName += "_1";
                transposed.Columns.Add(colName, typeof(string));
            }

            for (int c = 0; c < input.Columns.Count; c++)
            {
                DataRow newRow = transposed.NewRow();
                newRow[0] = input.Columns[c].ColumnName;

                for (int r = 0; r < input.Rows.Count; r++)
                {
                    newRow[r + 1] = input.Rows[r][c]?.ToString()?.Trim('\r', '\n', ' ');
                }
                transposed.Rows.Add(newRow);
            }

            return transposed;
        }

        private DataTable PivotCategoryTable(DataTable stackedTable)
        {
            // Col 0 = Category (Subgroup / Part), Col 1 = Measurement
            var groups = new List<(string Name, List<string> Values)>();
            var lookup = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

            foreach (DataRow row in stackedTable.Rows)
            {
                string rawCategory = row[0]?.ToString()?.Trim();
                string categoryName = string.IsNullOrWhiteSpace(rawCategory) ? "Group_1" : rawCategory;

                if (!lookup.TryGetValue(categoryName, out var values))
                {
                    values = new List<string>();
                    lookup[categoryName] = values;
                    groups.Add((categoryName, values));
                }

                values.Add(row[1]?.ToString()?.Trim() ?? "0");
            }

            var result = new DataTable();
            if (groups.Count == 0) return result;

            int maxObservations = groups.Max(g => g.Values.Count);

            if (_categoriesAsColumns)
            {
                // Distinct categories -> Columns | Observations -> Rows (Capability)
                foreach (var group in groups)
                {
                    string colName = group.Name;
                    while (result.Columns.Contains(colName)) colName += "_1";
                    result.Columns.Add(colName, typeof(string));
                }

                for (int r = 0; r < maxObservations; r++)
                {
                    DataRow newRow = result.NewRow();
                    for (int c = 0; c < groups.Count; c++)
                    {
                        newRow[c] = r < groups[c].Values.Count ? groups[c].Values[r] : "0";
                    }
                    result.Rows.Add(newRow);
                }
            }
            else
            {
                // Distinct categories -> Rows | Observations -> Columns (Gage R&R by Part)
                for (int c = 0; c < maxObservations; c++)
                {
                    result.Columns.Add($"Rep_{c + 1}", typeof(string));
                }

                foreach (var group in groups)
                {
                    DataRow newRow = result.NewRow();
                    for (int c = 0; c < maxObservations; c++)
                    {
                        newRow[c] = c < group.Values.Count ? group.Values[c] : "0";
                    }
                    result.Rows.Add(newRow);
                }
            }

            return result;
        }

        #endregion

        #region Dynamic Column & Category Mapping + Visual Reordering

        private void ModeTab_Changed(object sender, RoutedEventArgs e)
        {
            if (PanelColumnsMapping == null || PanelCategoriesMapping == null) return;

            IsCategoryMode = RbTabCategories?.IsChecked == true;
            PanelColumnsMapping.Visibility = IsCategoryMode ? Visibility.Collapsed : Visibility.Visible;
            PanelCategoriesMapping.Visibility = IsCategoryMode ? Visibility.Visible : Visibility.Collapsed;

            UpdateGridColumnVisuals();
            UpdateStatusUI();
        }

        private void GenerateFactorMappingUI()
        {
            if (FactorMappingContainer == null) return;

            FactorMappingContainer.Children.Clear();
            _factorComboBoxes.Clear();

            if (_rawExtractedData == null || _rawExtractedData.Columns.Count == 0)
                return;

            List<string> columnNames = _rawExtractedData.Columns.Cast<DataColumn>()
                                                      .Select(c => c.ColumnName)
                                                      .ToList();

            for (int i = 0; i < RequiredDimensions; i++)
            {
                var factorCard = new StackPanel
                {
                    Orientation = Orientation.Vertical,
                    Margin = new Thickness(0, 0, 0, 12)
                };

                var label = new TextBlock
                {
                    Text = $"Factor {i + 1}:",
                    FontSize = 12,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = (Brush)FindResource("TextSecondary"),
                    Margin = new Thickness(0, 0, 0, 4)
                };

                var comboBox = new ComboBox
                {
                    ItemsSource = columnNames,
                    Height = 32,
                    SelectedIndex = Math.Min(i, columnNames.Count - 1)
                };

                comboBox.SelectionChanged += (s, e) => UpdateGridColumnVisuals();

                _factorComboBoxes.Add(comboBox);
                factorCard.Children.Add(label);
                factorCard.Children.Add(comboBox);

                FactorMappingContainer.Children.Add(factorCard);
            }
        }

        private void GenerateCategoryMappingUI()
        {
            if (CategoryMappingContainer == null) return;

            CategoryMappingContainer.Children.Clear();
            _categoryComboBoxes.Clear();

            if (_rawExtractedData == null || _rawExtractedData.Columns.Count == 0 || _categoryLabels.Length == 0)
                return;

            List<string> columnNames = _rawExtractedData.Columns.Cast<DataColumn>()
                                                      .Select(c => c.ColumnName)
                                                      .ToList();

            for (int i = 0; i < _categoryLabels.Length; i++)
            {
                var categoryCard = new StackPanel
                {
                    Orientation = Orientation.Vertical,
                    Margin = new Thickness(0, 0, 0, 12)
                };

                var label = new TextBlock
                {
                    Text = $"{_categoryLabels[i]}:",
                    FontSize = 12,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = (Brush)FindResource("TextSecondary"),
                    Margin = new Thickness(0, 0, 0, 4)
                };

                var comboBox = new ComboBox
                {
                    ItemsSource = columnNames,
                    Height = 32,
                    SelectedIndex = Math.Min(i, columnNames.Count - 1)
                };

                comboBox.SelectionChanged += (s, e) => UpdateGridColumnVisuals();

                _categoryComboBoxes.Add(comboBox);
                categoryCard.Children.Add(label);
                categoryCard.Children.Add(comboBox);

                CategoryMappingContainer.Children.Add(categoryCard);
            }
        }

        private void UpdateGridColumnVisuals()
        {
            if (DataPreviewGrid == null || DataPreviewGrid.Columns.Count == 0) return;

            List<string> selectedColNames = ActiveComboBoxes
                .Select(cb => cb.SelectedItem?.ToString())
                .Where(name => !string.IsNullOrEmpty(name))
                .Distinct()
                .ToList();

            var targetOrder = new List<(DataGridColumn Column, int TargetIndex, bool IsSelected)>();

            int index = 0;
            foreach (string name in selectedColNames)
            {
                var col = DataPreviewGrid.Columns.FirstOrDefault(c => c.Header?.ToString() == name);
                if (col != null)
                {
                    targetOrder.Add((col, index++, true));
                }
            }

            foreach (var col in DataPreviewGrid.Columns)
            {
                string colHeader = col.Header?.ToString();
                if (!selectedColNames.Contains(colHeader))
                {
                    targetOrder.Add((col, index++, false));
                }
            }

            foreach (var item in targetOrder.OrderBy(x => x.TargetIndex))
            {
                item.Column.DisplayIndex = item.TargetIndex;
                item.Column.CellStyle = CreateCellStyle(item.IsSelected ? 1.0 : 0.4, item.IsSelected);
                item.Column.HeaderStyle = CreateHeaderStyle(item.IsSelected ? 1.0 : 0.4, item.IsSelected);
            }
        }

        private Style CreateCellStyle(double opacity, bool isSelected)
        {
            var style = new Style(typeof(DataGridCell));
            style.Setters.Add(new Setter(UIElement.OpacityProperty, opacity));

            if (isSelected)
            {
                style.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.SemiBold));
            }

            return style;
        }

        private Style CreateHeaderStyle(double opacity, bool isSelected)
        {
            var style = new Style(typeof(DataGridColumnHeader));
            style.Setters.Add(new Setter(UIElement.OpacityProperty, opacity));

            if (isSelected)
            {
                style.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.Bold));
                if (Resources.Contains("AccentColor") || Application.Current.Resources.Contains("AccentColor"))
                {
                    style.Setters.Add(new Setter(Control.ForegroundProperty, FindResource("AccentColor")));
                }
            }

            return style;
        }

        #endregion

        #region Drag and Drop Handling

        private void DataArea_PreviewDragOver(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);
                if (files != null && files.Length > 0)
                {
                    string ext = System.IO.Path.GetExtension(files[0]).ToLower();

                    if (AllowedExtensions.Contains(ext))
                    {
                        e.Effects = DragDropEffects.Copy;
                    }
                    else
                    {
                        e.Effects = DragDropEffects.None;
                    }

                    e.Handled = true;
                    return;
                }
            }

            e.Effects = DragDropEffects.None;
            e.Handled = true;
        }

        private async void DataArea_Drop(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);
                if (files != null && files.Length > 0)
                {
                    string droppedFile = files[0];
                    string extension = System.IO.Path.GetExtension(droppedFile).ToLower();

                    if (AllowedExtensions.Contains(extension))
                    {
                        _currentFilePath = droppedFile;
                        _rawCachedLines = null;

                        await ProcessAndDisplayDataAsync(reloadFromDisk: true);
                    }
                    else
                    {
                        ShowNotification(
                            LocalizedResourceHelper.GetString("Notif_DataImp_UnsupportedFormat_Title"),
                            string.Format(
                                LocalizedResourceHelper.GetString("Notif_DataImp_UnsupportedFormat_Msg1"),
                                extension),
                            NotificationType.Warning,
                            LocalizedResourceHelper.GetString("Notif_DataImp_UnsupportedFormat_Msg2"));
                    }
                }
            }
        }

        #endregion

        #region Helpers & Actions

        private char DetectDelimiter(string sampleLine)
        {
            int commas = sampleLine.Count(c => c == ',');
            int semicolons = sampleLine.Count(c => c == ';');
            int tabs = sampleLine.Count(c => c == '\t');

            if (semicolons > commas && semicolons > tabs) return ';';
            if (tabs > commas && tabs > semicolons) return '\t';
            return ',';
        }

        private void UpdateStatusUI()
        {
            if (TxtDatasetInfo == null) return;

            if (_rawExtractedData != null)
            {
                int activeSlots = IsCategoryMode ? _categoryLabels.Length : RequiredDimensions;
                string previewNote = _rawExtractedData.Rows.Count > MaxPreviewRows ? $" (Showing top {MaxPreviewRows} preview)" : "";
                TxtDatasetInfo.Text = $"Extracted: {_rawExtractedData.Rows.Count} Rows{previewNote} | {_rawExtractedData.Columns.Count} Columns Available | Configured Slots: {activeSlots}";
            }
        }

        private async void ChkHasHeaders_Click(object sender, RoutedEventArgs e) => await ProcessAndDisplayDataAsync(reloadFromDisk: false);

        private async void ChkTranspose_Click(object sender, RoutedEventArgs e) => await ProcessAndDisplayDataAsync(reloadFromDisk: false);

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private void BtnAccept_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_rawExtractedData == null || _rawExtractedData.Rows.Count == 0)
                {
                    ShowNotification(
                        LocalizedResourceHelper.GetString("Notif_DataImp_NoData_Title"),
                        LocalizedResourceHelper.GetString("Notif_DataImp_NoData_Msg1"),
                        NotificationType.Warning);
                    return;
                }

                var activeBoxes = ActiveComboBoxes;

                // Duplicate Column Mapping Warning
                var mappedColumns = activeBoxes
                    .Select(cb => cb.SelectedItem?.ToString())
                    .Where(name => !string.IsNullOrEmpty(name))
                    .ToList();

                var duplicateColumns = mappedColumns
                    .GroupBy(name => name, StringComparer.OrdinalIgnoreCase)
                    .Where(g => g.Count() > 1)
                    .Select(g => g.Key)
                    .ToList();

                if (duplicateColumns.Count > 0)
                {
                    string duplicatedList = string.Join(", ", duplicateColumns);
                    bool? confirmedDuplicates = ShowNotification(
                        LocalizedResourceHelper.GetString("Notif_DataImp_DuplicateMapping_Title"),
                        string.Format(
                            LocalizedResourceHelper.GetString("Notif_DataImp_DuplicateMapping_Msg1"),
                            duplicatedList),
                        NotificationType.Warning,
                        LocalizedResourceHelper.GetString("Notif_DataImp_DuplicateMapping_Msg2"),
                        showCancelButton: true);

                    if (confirmedDuplicates != true)
                    {
                        return;
                    }
                }

                var selectedTable = new DataTable();

                for (int i = 0; i < activeBoxes.Count; i++)
                {
                    string selectedColName = activeBoxes[i].SelectedItem?.ToString();
                    string fallbackPrefix = IsCategoryMode && i < _categoryLabels.Length
                        ? _categoryLabels[i]
                        : $"Factor_{i + 1}";

                    string colName = !string.IsNullOrEmpty(selectedColName) ? selectedColName : fallbackPrefix;

                    while (selectedTable.Columns.Contains(colName)) colName += "_1";
                    selectedTable.Columns.Add(colName, typeof(string));
                }

                foreach (DataRow sourceRow in _rawExtractedData.Rows)
                {
                    DataRow newRow = selectedTable.NewRow();
                    for (int i = 0; i < activeBoxes.Count; i++)
                    {
                        string selectedColName = activeBoxes[i].SelectedItem?.ToString();
                        if (!string.IsNullOrEmpty(selectedColName) && _rawExtractedData.Columns.Contains(selectedColName))
                        {
                            newRow[i] = sourceRow[selectedColName];
                        }
                    }
                    selectedTable.Rows.Add(newRow);
                }

                // Automatically pivot [Category, Measurement] into unstacked columns
                ExtractedData = (IsCategoryMode && selectedTable.Columns.Count == 2)
                    ? PivotCategoryTable(selectedTable)
                    : selectedTable;

                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                ShowNotification(
                    LocalizedResourceHelper.GetString("Notif_DataImp_Ex_AcceptData_Title"),
                    ex.Message,
                    NotificationType.Destructive);
            }
        }

        #endregion
    }
}