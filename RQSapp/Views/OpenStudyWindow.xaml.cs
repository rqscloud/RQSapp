using CommunityToolkit.Mvvm.Input;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using RQSapp.Core.Studies;
using RQSapp.Persistence;
using RQSapp.Resources.Languages;
using RQSapp.Services;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace RQSapp.Views
{
    public partial class OpenStudyWindow : Window, INotifyPropertyChanged
    {
        private const string AllOption = "All";

        private static readonly string[] ExcludedStandardTypes =
        {
            "Reference",
            "Instrument",
            "CorrectiveAction"
        };

        private readonly StudyRepository _repository;
        private readonly ApplicationStateService _appState;
        private readonly bool _isImportMode;
        private List<StudyRecord> _allStudyRecords = new();

        public StudyRecord? SelectedRecord { get; private set; }

        public ObservableCollection<StudyRecord> FilteredStudies { get; } = new();
        public ObservableCollection<string> AvailableStudyTypes { get; } = new();

        public string HeaderTitle => _isImportMode ? "Import RQS Reference Template" : "Open Study";
        public string PrimaryActionText => _isImportMode ? "Import Template" : "Open Study";
        public bool IsStudyTypeFilterEnabled => !_isImportMode;

        #region Filter & Selection Properties

        private string _idFilter = string.Empty;
        public string IdFilter
        {
            get => _idFilter;
            set { if (SetProperty(ref _idFilter, value)) ApplyFilter(); }
        }

        private string _nameFilter = string.Empty;
        public string NameFilter
        {
            get => _nameFilter;
            set { if (SetProperty(ref _nameFilter, value)) ApplyFilter(); }
        }

        private string _selectedStudyType = AllOption;
        public string SelectedStudyType
        {
            get => _selectedStudyType;
            set { if (SetProperty(ref _selectedStudyType, value)) ApplyFilter(); }
        }

        private DateTime? _selectedCreatedDate;
        public DateTime? SelectedCreatedDate
        {
            get => _selectedCreatedDate;
            set { if (SetProperty(ref _selectedCreatedDate, value)) ApplyFilter(); }
        }

        private DateTime? _selectedLastModifiedDate;
        public DateTime? SelectedLastModifiedDate
        {
            get => _selectedLastModifiedDate;
            set { if (SetProperty(ref _selectedLastModifiedDate, value)) ApplyFilter(); }
        }

        private StudyRecord? _selectedStudy;
        public StudyRecord? SelectedStudy
        {
            get => _selectedStudy;
            set => SetProperty(ref _selectedStudy, value);
        }

        #endregion

        public ICommand ClearFiltersCommand { get; }

        public OpenStudyWindow() : this(false) { }

        public OpenStudyWindow(bool isImportMode)
        {
            InitializeComponent();
            DataContext = this;

            _isImportMode = isImportMode;
            _repository = App.ServiceProvider.GetService<StudyRepository>()!;
            _appState = App.ServiceProvider.GetService<ApplicationStateService>()!;

            if (_isImportMode)
            {
                Title = "Import RQS Reference Template";
            }

            ClearFiltersCommand = new RelayCommand(ClearFilters);

            LoadStudies();
        }

        private void LoadStudies()
        {
            RefreshStudies();
        }

        private void RefreshStudies()
        {
            int? previousSelectedId = SelectedStudy?.Id;
            string previousType = SelectedStudyType;

            var loadedRecords = new List<StudyRecord>();

            try
            {
                string connectionString = $"Data Source={AppPaths.DatabasePath}";
                using var connection = new SqliteConnection(connectionString);
                connection.Open();

                using var command = connection.CreateCommand();
                command.CommandText = "SELECT Id, StudyType, StudyName, CreatedAt, LastModifiedAt FROM Studies ORDER BY LastModifiedAt DESC";

                using var reader = command.ExecuteReader();
                while (reader.Read())
                {
                    string studyType = reader.IsDBNull(1) ? string.Empty : reader.GetString(1);

                    if (_isImportMode)
                    {
                        if (!string.Equals(studyType, "Reference", StringComparison.OrdinalIgnoreCase))
                            continue;
                    }
                    else
                    {
                        if (ExcludedStandardTypes.Contains(studyType, StringComparer.OrdinalIgnoreCase))
                            continue;
                    }

                    loadedRecords.Add(new StudyRecord
                    {
                        Id = reader.GetInt32(0),
                        StudyType = studyType,
                        StudyName = reader.IsDBNull(2) ? string.Empty : reader.GetString(2),
                        CreatedAt = ParseSqliteDateTime(reader.IsDBNull(3) ? null : reader.GetString(3)),
                        LastModifiedAt = ParseSqliteDateTime(reader.IsDBNull(4) ? null : reader.GetString(4))
                    });
                }

                _allStudyRecords = loadedRecords;
            }
            catch (Exception ex)
            {
                _allStudyRecords = new List<StudyRecord>();
                ShowNotification(
                    LocalizedResourceHelper.GetString("Notif_OpenStudy_Ex_Refresh_Title"),
                    ex.Message,
                    NotificationType.Destructive);
            }

            PopulateStudyTypesDropdown();

            _selectedStudyType = _isImportMode
                ? (AvailableStudyTypes.FirstOrDefault(t => t != AllOption) ?? AllOption)
                : (AvailableStudyTypes.Contains(previousType) ? previousType : AllOption);

            OnPropertyChanged(nameof(SelectedStudyType));

            ApplyFilter();

            if (previousSelectedId.HasValue)
            {
                SelectedStudy = FilteredStudies.FirstOrDefault(s => s.Id == previousSelectedId.Value);
            }
        }

        private void PopulateStudyTypesDropdown()
        {
            AvailableStudyTypes.Clear();
            AvailableStudyTypes.Add(AllOption);

            var distinctTypes = _allStudyRecords
                .Select(r => r.StudyType)
                .Where(t => !string.IsNullOrWhiteSpace(t))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(t => t);

            foreach (var type in distinctTypes)
            {
                AvailableStudyTypes.Add(type);
            }
        }

        private void ApplyFilter()
        {
            var query = _allStudyRecords.AsEnumerable();

            // 1. ID Filter
            if (!string.IsNullOrWhiteSpace(IdFilter))
            {
                string idQuery = IdFilter.Trim();
                query = query.Where(r => r.Id.ToString(CultureInfo.InvariantCulture).Contains(idQuery, StringComparison.OrdinalIgnoreCase));
            }

            // 2. Study Name Filter
            if (!string.IsNullOrWhiteSpace(NameFilter))
            {
                string nameQuery = NameFilter.Trim();
                query = query.Where(r => r.StudyName != null && r.StudyName.Contains(nameQuery, StringComparison.OrdinalIgnoreCase));
            }

            // 3. Study Type Filter
            if (!string.IsNullOrEmpty(SelectedStudyType) && SelectedStudyType != AllOption)
            {
                query = query.Where(r => string.Equals(r.StudyType, SelectedStudyType, StringComparison.OrdinalIgnoreCase));
            }

            // 4. Created At Date Filter (exact calendar day match)
            if (SelectedCreatedDate.HasValue)
            {
                DateTime targetCreated = SelectedCreatedDate.Value.Date;
                query = query.Where(r => r.CreatedAt.Date == targetCreated);
            }

            // 5. Last Modified At Date Filter (exact calendar day match)
            if (SelectedLastModifiedDate.HasValue)
            {
                DateTime targetModified = SelectedLastModifiedDate.Value.Date;
                query = query.Where(r => r.LastModifiedAt.Date == targetModified);
            }

            FilteredStudies.Clear();
            foreach (var item in query)
            {
                FilteredStudies.Add(item);
            }
        }

        private void ClearFilters()
        {
            _idFilter = string.Empty;
            _nameFilter = string.Empty;
            _selectedStudyType = _isImportMode
                ? (AvailableStudyTypes.FirstOrDefault(t => t != AllOption) ?? AllOption)
                : AllOption;
            _selectedCreatedDate = null;
            _selectedLastModifiedDate = null;

            OnPropertyChanged(nameof(IdFilter));
            OnPropertyChanged(nameof(NameFilter));
            OnPropertyChanged(nameof(SelectedStudyType));
            OnPropertyChanged(nameof(SelectedCreatedDate));
            OnPropertyChanged(nameof(SelectedLastModifiedDate));

            ApplyFilter();
        }

        private void StudiesGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left)
                return;

            var row = FindVisualParent<DataGridRow>(e.OriginalSource as DependencyObject);
            if (row?.Item is StudyRecord clickedRecord)
            {
                SelectedStudy = clickedRecord;
                HandleSelection();
            }
        }

        private void Open_Click(object sender, RoutedEventArgs e)
        {
            HandleSelection();
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private void Delete_Click(object sender, RoutedEventArgs e)
        {
            // 1. No Study Selected Guard
            if (SelectedStudy == null)
            {
                ShowNotification(
                    LocalizedResourceHelper.GetString("Notif_OpenStudy_SelRequired_Title"),
                    LocalizedResourceHelper.GetString("Notif_OpenStudy_SelectToDelete_Msg1"),
                    NotificationType.Warning);
                return;
            }

            // 2. Confirm Permanent Deletion
            bool? confirmResult = ShowNotification(
                LocalizedResourceHelper.GetString("Notif_OpenStudy_ConfirmDelete_Title"),
                string.Format(
                    LocalizedResourceHelper.GetString("Notif_OpenStudy_ConfirmDelete_Msg1"),
                    SelectedStudy.StudyName,
                    SelectedStudy.Id),
                NotificationType.Destructive,
                LocalizedResourceHelper.GetString("Notif_OpenStudy_ConfirmDelete_Msg2"),
                showCancelButton: true);

            if (confirmResult != true)
                return;

            int targetId = SelectedStudy.Id;

            try
            {
                // 3. Execute DELETE in SQLite
                string connectionString = $"Data Source={AppPaths.DatabasePath}";
                using (var connection = new SqliteConnection(connectionString))
                {
                    connection.Open();
                    using var command = connection.CreateCommand();
                    command.CommandText = "DELETE FROM Studies WHERE Id = @Id";
                    command.Parameters.AddWithValue("@Id", targetId);
                    command.ExecuteNonQuery();
                }

                // 4. Clear active study and its change-tracking snapshot if it was deleted
                if (_appState?.CurrentStudy != null && _appState.CurrentStudy.Id == targetId)
                {
                    _appState.RemoveSnapshot(_appState.CurrentStudy);
                    _appState.CurrentStudy = null;
                }

                // 5. Refresh list and notify user
                RefreshStudies();

                ShowNotification(
                    LocalizedResourceHelper.GetString("Notif_OpenStudy_Deleted_Title"),
                    LocalizedResourceHelper.GetString("Notif_OpenStudy_Deleted_Msg1"),
                    NotificationType.Informative);
            }
            catch (Exception ex)
            {
                ShowNotification(
                    LocalizedResourceHelper.GetString("Notif_OpenStudy_Ex_Delete_Title"),
                    ex.Message,
                    NotificationType.Destructive);
            }
        }

        private void HandleSelection()
        {
            // 1. No Study Selected Guard
            if (SelectedStudy == null)
            {
                string promptKey = _isImportMode
                    ? "Notif_OpenStudy_SelectTemplate_Msg1"
                    : "Notif_OpenStudy_SelectStudy_Msg1";

                ShowNotification(
                    LocalizedResourceHelper.GetString("Notif_OpenStudy_NoSelection_Title"),
                    LocalizedResourceHelper.GetString(promptKey),
                    NotificationType.Warning);
                return;
            }

            try
            {
                if (_isImportMode)
                {
                    string connectionString = $"Data Source={AppPaths.DatabasePath}";
                    StudyRecord? realDbRecord = null;

                    using (var connection = new SqliteConnection(connectionString))
                    {
                        connection.Open();
                        using var command = connection.CreateCommand();
                        command.CommandText = "SELECT Id, StudyType, StudyName, CreatedAt, LastModifiedAt, Version, MetadataJson, DataJson, ResultJson FROM Studies WHERE Id = @Id";
                        command.Parameters.AddWithValue("@Id", SelectedStudy.Id);

                        using var reader = command.ExecuteReader();
                        if (reader.Read())
                        {
                            realDbRecord = new StudyRecord
                            {
                                Id = reader.GetInt32(0),
                                StudyType = reader.IsDBNull(1) ? string.Empty : reader.GetString(1),
                                StudyName = reader.IsDBNull(2) ? string.Empty : reader.GetString(2),
                                CreatedAt = ParseSqliteDateTime(reader.IsDBNull(3) ? null : reader.GetString(3)),
                                LastModifiedAt = ParseSqliteDateTime(reader.IsDBNull(4) ? null : reader.GetString(4)),
                                Version = reader.IsDBNull(5) ? 1 : reader.GetInt32(5),
                                MetadataJson = reader.IsDBNull(6) ? string.Empty : reader.GetString(6),
                                DataJson = reader.IsDBNull(7) ? string.Empty : reader.GetString(7),
                                ResultJson = reader.IsDBNull(8) ? string.Empty : reader.GetString(8)
                            };
                        }
                    }

                    if (realDbRecord != null)
                    {
                        SelectedRecord = realDbRecord;
                        DialogResult = true;
                        Close();
                    }
                    else
                    {
                        ShowNotification(
                            LocalizedResourceHelper.GetString("Notif_OpenStudy_DbReadError_Title"),
                            LocalizedResourceHelper.GetString("Notif_OpenStudy_TemplateNotFound_Msg1"),
                            NotificationType.Destructive);
                    }

                    return;
                }

                // Standard Open Study Mode: resolve full IStudy instance
                IStudy? fullStudy = _repository.LoadAll().FirstOrDefault(s => s.Id == SelectedStudy.Id);

                if (fullStudy == null)
                {
                    ShowNotification(
                        LocalizedResourceHelper.GetString("Notif_OpenStudy_NotFound_Title"),
                        LocalizedResourceHelper.GetString("Notif_OpenStudy_NotFound_Msg1"),
                        NotificationType.Destructive);
                    return;
                }

                var appState = _appState ?? App.ServiceProvider.GetRequiredService<ApplicationStateService>();
                fullStudy.IsDirty = false;
                appState.CurrentStudy = fullStudy;
                appState.CaptureSnapshot();

                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                ShowNotification(
                    LocalizedResourceHelper.GetString("Notif_OpenStudy_Ex_Open_Title"),
                    ex.Message,
                    NotificationType.Destructive);
            }
        }

        private static DateTime ParseSqliteDateTime(string? rawValue)
        {
            if (!string.IsNullOrWhiteSpace(rawValue) && DateTime.TryParse(rawValue, out DateTime parsed))
            {
                return parsed;
            }
            return DateTime.MinValue;
        }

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

        private static T? FindVisualParent<T>(DependencyObject? child) where T : DependencyObject
        {
            while (child != null)
            {
                if (child is T parent)
                    return parent;

                child = VisualTreeHelper.GetParent(child);
            }
            return null;
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
        {
            if (EqualityComparer<T>.Default.Equals(field, value)) return false;
            field = value;
            OnPropertyChanged(propertyName);
            return true;
        }

        protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}