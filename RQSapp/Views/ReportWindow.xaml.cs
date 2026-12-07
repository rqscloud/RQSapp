using Microsoft.Win32;
using RQSapp.Core.Models;
using RQSapp.Core.Studies;
using RQSapp.Reports;
using RQSapp.Resources.Languages;
using RQSapp.ViewModels;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace RQSapp.Views.Reports
{
    public partial class ReportWindow : Window
    {
        private const double PageWidth = 816;   // 8.5" at 96 DPI
        private const double PageHeight = 1056; // 11.0" at 96 DPI
        private const double MarginX = 52;
        private const double MarginYTop = 36;
        private const double MarginYBottom = 48;
        private const double UsableWidth = PageWidth - (MarginX * 2);               // 712 px
        private const double UsableHeight = PageHeight - MarginYTop - MarginYBottom; // 972 px

        public ReportViewModel ViewModel { get; }

        public ReportWindow(ReportModel model, IAuditPayloadProvider? auditProvider = null, int? originStudyId = null)
        {
            InitializeComponent();

            ViewModel = new ReportViewModel(model, auditProvider, originStudyId);
            DataContext = ViewModel;

            BindViewModelEvents();

            Loaded += (s, e) => ViewModel.InitializeOnLoaded();
        }

        public ReportWindow(ReportModel model, IStudy sourceStudy, IAuditPayloadProvider? auditProvider = null)
    : this(AttachAndReturn(model, sourceStudy), auditProvider, sourceStudy?.Id > 0 ? sourceStudy.Id : null)
        {
        }

        private static ReportModel AttachAndReturn(ReportModel model, IStudy sourceStudy)
        {
            model.AttachSourceStudy(sourceStudy);
            return model;
        }

        private void BindViewModelEvents()
        {
            ViewModel.RenderRequested += RenderPaginatedDocument;
            ViewModel.PrintRequested += PrintReportDocument;

            ViewModel.OpenLogoFileRequested += () =>
            {
                var openFileDialog = new OpenFileDialog
                {
                    Title = LocalizedResourceHelper.GetString("Rep_Dlg_SelectLogoTitle"),
                    Filter = LocalizedResourceHelper.GetString("Rep_Dlg_SelectLogoFilter")
                };
                return openFileDialog.ShowDialog() == true ? openFileDialog.FileName : null;
            };

            ViewModel.SavePlotFileRequested += defaultName =>
            {
                var saveFileDialog = new SaveFileDialog
                {
                    Title = LocalizedResourceHelper.GetString("Rep_Dlg_ExportPlotTitle"),
                    Filter = LocalizedResourceHelper.GetString("Rep_Dlg_ExportPlotFilter"),
                    FileName = defaultName
                };
                return saveFileDialog.ShowDialog() == true ? saveFileDialog.FileName : null;
            };

            ViewModel.OpenDefenseWindowRequested += payload =>
            {
                var defenseWin = new DefenseWindow(payload)
                {
                    Owner = this,
                    WindowStartupLocation = WindowStartupLocation.CenterOwner
                };

                defenseWin.NormRelationReady += block =>
                {
                    ViewModel.ApplyNormRelationBlock(block);
                };

                defenseWin.Show();
            };

            ViewModel.NotificationRequested += (title, msg1, type, msg2) =>
            {
                var notifyWin = new NotificationWindow(title, msg1, type, msg2, null, showCancelButton: false)
                {
                    Owner = this
                };
                notifyWin.ShowDialog();
            };

            ViewModel.AlertRequested += (title, message, icon) =>
            {
                MessageBox.Show(this, message, title, MessageBoxButton.OK, icon);
            };
        }

        // =========================================================================
        // XAML CLICK FORWARDERS (Preserves ReportWindow.xaml Unchanged)
        // =========================================================================

        private void ImageImport_Click(object sender, RoutedEventArgs e)
            => ViewModel.ImportLogoCommand.Execute(null);

        private void ExportReport_Click(object sender, RoutedEventArgs e)
            => ViewModel.ExportReportCommand.Execute(null);

        private void GenerateDefense_Click(object sender, RoutedEventArgs e)
            => ViewModel.GenerateDefenseCommand.Execute(null);

        private void CreateCorrectiveAction_Click(object sender, RoutedEventArgs e)
            => ViewModel.CreateCorrectiveActionCommand.Execute(null);

        private void CreatePreventiveAction_Click(object sender, RoutedEventArgs e)
            => ViewModel.CreatePreventiveActionCommand.Execute(null);

        // =========================================================================
        // CORE PAGINATION ENGINE (Sub-Element Level Granularity)
        // =========================================================================

        private List<StackPanel> BuildReportPages()
        {
            var reportModel = ViewModel.ReportModel;
            var pages = new List<StackPanel>();
            var fullHeaderUI = CreateFullHeaderUI(reportModel);
            var renderableBlocks = reportModel.GetRenderableBlocks().ToList();

            var currentPageCanvas = CreatePageCanvas();
            pages.Add(currentPageCanvas);

            currentPageCanvas.Children.Add(fullHeaderUI);
            double currentUsedHeight = MeasureElementHeight(fullHeaderUI);

            foreach (var block in renderableBlocks)
            {
                var elements = DeconstructBlockToUIElements(block);

                foreach (var elementUI in elements)
                {
                    double elementHeight = MeasureElementHeight(elementUI);

                    if (currentUsedHeight + elementHeight > UsableHeight)
                    {
                        currentPageCanvas = CreatePageCanvas();
                        pages.Add(currentPageCanvas);

                        var subHeaderUI = CreateSubHeaderUI(reportModel);
                        currentPageCanvas.Children.Add(subHeaderUI);
                        currentUsedHeight = MeasureElementHeight(subHeaderUI);
                    }

                    currentPageCanvas.Children.Add(elementUI);
                    currentUsedHeight += elementHeight;
                }
            }

            int totalPages = pages.Count;
            for (int i = 0; i < totalPages; i++)
            {
                UpdatePageNumbers(pages[i], i + 1, totalPages);
            }

            return pages;
        }

        private List<UIElement> DeconstructBlockToUIElements(ReportBlock block)
        {
            var elements = new List<UIElement>();
            UIElement? sectionHeaderUI = CreateSectionHeaderUI(block.Title);

            switch (block)
            {
                case KeyValueBlock kv:
                    {
                        var grid = new UniformGrid { Columns = 2, Margin = new Thickness(0, 4, 0, 8) };
                        foreach (var pair in kv.Items)
                        {
                            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 4) };
                            row.Children.Add(new System.Windows.Controls.TextBlock { Text = $"{pair.Key}: ", Style = (Style)Resources["DocLabel"], Width = 150 });
                            row.Children.Add(new System.Windows.Controls.TextBlock { Text = pair.Value, Style = (Style)Resources["DocValue"] });
                            grid.Children.Add(row);
                        }

                        elements.Add(CombineHeaderAndContent(sectionHeaderUI, grid));
                        break;
                    }

                case RQSapp.Reports.TextBlock tb:
                    {
                        var groups = new List<List<string>>();
                        List<string>? currentGroup = null;

                        foreach (var paragraph in tb.Paragraphs)
                        {
                            bool isHeader = paragraph.Contains("[REQUIRED]") || paragraph.Contains("[SUGGESTION]") || paragraph.Contains("[INFO]");
                            if (isHeader)
                            {
                                currentGroup = new List<string> { paragraph };
                                groups.Add(currentGroup);
                            }
                            else if (currentGroup != null)
                            {
                                currentGroup.Add(paragraph);
                            }
                            else
                            {
                                groups.Add(new List<string> { paragraph });
                            }
                        }

                        bool isFirst = true;
                        foreach (var group in groups)
                        {
                            bool isCallout = group[0].Contains("[REQUIRED]") || group[0].Contains("[SUGGESTION]") || group[0].Contains("[INFO]");

                            UIElement elementUI = isCallout
                                ? BuildCalloutCardUI(group)
                                : new System.Windows.Controls.TextBlock
                                {
                                    Text = string.Join(Environment.NewLine, group),
                                    Style = (Style)Resources["DocBase"],
                                    TextWrapping = TextWrapping.Wrap,
                                    Margin = new Thickness(0, 2, 0, 6)
                                };

                            if (isFirst)
                            {
                                elements.Add(CombineHeaderAndContent(sectionHeaderUI, elementUI));
                                isFirst = false;
                            }
                            else
                            {
                                var wrapper = new StackPanel { Margin = new Thickness(0, 0, 0, 6) };
                                wrapper.Children.Add(elementUI);
                                elements.Add(wrapper);
                            }
                        }

                        if (isFirst && sectionHeaderUI != null) elements.Add(sectionHeaderUI);
                        break;
                    }

                case RQSapp.Reports.TableBlock tableBlock:
                    {
                        bool isFirst = true;
                        foreach (var obsTable in tableBlock.Tables)
                        {
                            UIElement tableUI = BuildSingleTableUI(obsTable);

                            if (isFirst)
                            {
                                elements.Add(CombineHeaderAndContent(sectionHeaderUI, tableUI));
                                isFirst = false;
                            }
                            else
                            {
                                elements.Add(tableUI);
                            }
                        }
                        if (isFirst && sectionHeaderUI != null) elements.Add(sectionHeaderUI);
                        break;
                    }

                case RQSapp.Reports.PlotGalleryBlock pb:
                    {
                        bool isFirst = true;
                        foreach (var plot in pb.Plots)
                        {
                            UIElement plotUI = BuildSinglePlotCardUI(plot);

                            if (isFirst)
                            {
                                elements.Add(CombineHeaderAndContent(sectionHeaderUI, plotUI));
                                isFirst = false;
                            }
                            else
                            {
                                elements.Add(plotUI);
                            }
                        }
                        if (isFirst && sectionHeaderUI != null) elements.Add(sectionHeaderUI);
                        break;
                    }
                case RQSapp.Reports.NormRelationBlock normBlock:
                    {
                        bool isFirst = true;

                        // 1. Render the edited defense text line-by-line with styling
                        var lines = (normBlock.DefenseContent ?? string.Empty)
                            .Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);

                        foreach (var rawLine in lines)
                        {
                            string line = rawLine.TrimEnd();
                            if (string.IsNullOrWhiteSpace(line))
                                continue;

                            UIElement lineUI = BuildDefenseLineUI(line);

                            if (isFirst)
                            {
                                elements.Add(CombineHeaderAndContent(sectionHeaderUI, lineUI));
                                isFirst = false;
                            }
                            else
                            {
                                elements.Add(lineUI);
                            }
                        }

                        // 2. Render the Approver Name & Signature block below the defense
                        if (!string.IsNullOrWhiteSpace(normBlock.ApproverName) ||
                            (normBlock.SignatureImageBytes != null && normBlock.SignatureImageBytes.Length > 0))
                        {
                            UIElement signatureUI = BuildSignatureBlockUI(normBlock);

                            if (isFirst)
                            {
                                elements.Add(CombineHeaderAndContent(sectionHeaderUI, signatureUI));
                                isFirst = false;
                            }
                            else
                            {
                                elements.Add(signatureUI);
                            }
                        }

                        if (isFirst && sectionHeaderUI != null)
                            elements.Add(sectionHeaderUI);

                        break;
                    }
            }

            return elements;
        }

        // =========================================================================
        // ATOMIC SUB-ELEMENT BUILDERS
        // =========================================================================

        private static UIElement? CreateSectionHeaderUI(string title)
        {
            if (string.IsNullOrWhiteSpace(title)) return null;

            var headerStack = new StackPanel { Margin = new Thickness(0, 4, 0, 6) };
            headerStack.Children.Add(new System.Windows.Controls.TextBlock
            {
                Text = title.ToUpper(),
                Style = (Style)Application.Current.Resources["SectionTitle"]
            });
            headerStack.Children.Add(new Separator { Style = (Style)Application.Current.Resources["HRule"] });
            return headerStack;
        }

        private static UIElement CombineHeaderAndContent(UIElement? header, UIElement content)
        {
            if (header == null) return content;

            var container = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
            container.Children.Add(header);
            container.Children.Add(content);
            return container;
        }

        private UIElement BuildCalloutCardUI(List<string> paragraphs)
        {
            string firstParagraph = paragraphs.FirstOrDefault() ?? string.Empty;
            string level = LocalizedResourceHelper.GetString("Rep_Badge_Info");
            string strokeColor = "#2563EB";
            string bgColor = "#EFF6FF";

            if (firstParagraph.Contains("[REQUIRED]"))
            {
                level = LocalizedResourceHelper.GetString("Rep_Badge_Required");
                strokeColor = "#DC2626";
                bgColor = "#FEF2F2";
            }
            else if (firstParagraph.Contains("[SUGGESTION]"))
            {
                level = LocalizedResourceHelper.GetString("Rep_Badge_Suggestion");
                strokeColor = "#D97706";
                bgColor = "#FFFBEB";
            }

            var calloutCard = new Border
            {
                Background = (Brush)new BrushConverter().ConvertFromString(bgColor)!,
                BorderBrush = (Brush)new BrushConverter().ConvertFromString("#E5E7EB")!,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Margin = new Thickness(0, 2, 0, 8),
                ClipToBounds = true
            };

            var calloutGrid = new Grid();
            calloutGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(4) });
            calloutGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var accentBar = new Border { Background = (Brush)new BrushConverter().ConvertFromString(strokeColor)! };
            Grid.SetColumn(accentBar, 0);
            calloutGrid.Children.Add(accentBar);

            var contentStack = new StackPanel { Margin = new Thickness(12, 8, 12, 8) };

            contentStack.Children.Add(new System.Windows.Controls.TextBlock
            {
                Text = level,
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                Foreground = (Brush)new BrushConverter().ConvertFromString(strokeColor)!,
                Margin = new Thickness(0, 0, 0, 2)
            });

            foreach (var paragraph in paragraphs)
            {
                string cleanMessage = paragraph
                    .Replace("• [REQUIRED]", "").Replace("• [SUGGESTION]", "").Replace("• [INFO]", "")
                    .Replace("[REQUIRED]", "").Replace("[SUGGESTION]", "").Replace("[INFO]", "")
                    .Trim();

                if (string.IsNullOrWhiteSpace(cleanMessage)) continue;

                contentStack.Children.Add(new System.Windows.Controls.TextBlock
                {
                    Text = cleanMessage,
                    Style = (Style)Resources["DocBase"],
                    FontSize = 11.5,
                    Foreground = (Brush)new BrushConverter().ConvertFromString("#1F2937")!,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 2, 0, 2)
                });
            }

            Grid.SetColumn(contentStack, 1);
            calloutGrid.Children.Add(contentStack);
            calloutCard.Child = calloutGrid;

            return calloutCard;
        }

        private UIElement BuildSinglePlotCardUI(ReportPlot plot)
        {
            var plotBorder = new Border
            {
                BorderBrush = (Brush)new BrushConverter().ConvertFromString("#E5E7EB")!,
                BorderThickness = new Thickness(1),
                Background = Brushes.White,
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(12),
                Margin = new Thickness(0, 4, 0, 10)
            };

            var containerGrid = new Grid();
            containerGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            containerGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var headerGrid = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            if (!string.IsNullOrEmpty(plot.Title))
            {
                var titleText = new System.Windows.Controls.TextBlock
                {
                    Text = plot.Title,
                    Style = (Style)Resources["DocBase"],
                    FontSize = 12,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = (Brush)new BrushConverter().ConvertFromString("#1F2937")!,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(titleText, 0);
                headerGrid.Children.Add(titleText);
            }

            var exportButton = new System.Windows.Controls.Button
            {
                Content = LocalizedResourceHelper.GetString("Rep_Btn_SavePng"),
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = (Brush)new BrushConverter().ConvertFromString("#2563EB")!,
                Background = (Brush)new BrushConverter().ConvertFromString("#EFF6FF")!,
                BorderBrush = (Brush)new BrushConverter().ConvertFromString("#BFDBFE")!,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8, 3, 8, 3),
                Cursor = System.Windows.Input.Cursors.Hand
            };

            byte[] localImageBytes = plot.ImageBytes;
            string safeTitle = string.Concat(plot.Title.Replace(" ", "_").Split(Path.GetInvalidFileNameChars()));
            string defaultFileName = $"{safeTitle}_Export.png";
            exportButton.Click += (s, e) => ViewModel.SavePlotToPng(localImageBytes, defaultFileName);

            Grid.SetColumn(exportButton, 1);
            headerGrid.Children.Add(exportButton);
            Grid.SetRow(headerGrid, 0);
            containerGrid.Children.Add(headerGrid);

            var plotImage = new System.Windows.Controls.Image
            {
                Source = ToImage(plot.ImageBytes),
                Height = 270,
                Stretch = Stretch.Uniform
            };
            RenderOptions.SetBitmapScalingMode(plotImage, BitmapScalingMode.HighQuality);

            Grid.SetRow(plotImage, 1);
            containerGrid.Children.Add(plotImage);
            plotBorder.Child = containerGrid;

            return plotBorder;
        }

        private UIElement BuildSingleTableUI(ObservationTable obsTable)
        {
            var tableContainer = new StackPanel
            {
                Margin = new Thickness(0, 4, 0, 10),
                HorizontalAlignment = HorizontalAlignment.Center
            };

            if (!string.IsNullOrEmpty(obsTable.TableTitle))
            {
                tableContainer.Children.Add(new System.Windows.Controls.TextBlock
                {
                    Text = obsTable.TableTitle,
                    Style = (Style)Resources["DocBase"],
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = (Brush)new BrushConverter().ConvertFromString("#374151")!,
                    Margin = new Thickness(0, 2, 0, 6),
                    TextAlignment = TextAlignment.Center
                });
            }

            var matrixBorder = new Border
            {
                BorderBrush = (Brush)new BrushConverter().ConvertFromString("#D1D5DB")!,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                HorizontalAlignment = HorizontalAlignment.Center,
                Background = Brushes.White
            };

            Grid.SetIsSharedSizeScope(matrixBorder, true);
            var rowStack = new StackPanel();

            if (obsTable.IsHorizontal)
            {
                var allValues = obsTable.MatrixRows.SelectMany(r => r).ToList();
                int columnsPerRow = 10;

                for (int i = 0; i < allValues.Count; i += columnsPerRow)
                {
                    var chunk = allValues.Skip(i).Take(columnsPerRow).ToList();
                    bool isEven = (i / columnsPerRow) % 2 == 0;
                    bool isLastRow = (i + columnsPerRow) >= allValues.Count;

                    var rowGrid = new Grid
                    {
                        Background = (Brush)new BrushConverter().ConvertFromString(isEven ? "#FFFFFF" : "#F9FAFB")!
                    };

                    for (int c = 0; c < columnsPerRow; c++)
                    {
                        rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto, SharedSizeGroup = $"Col_{c}" });
                        string cellText = c < chunk.Count ? chunk[c] : "";

                        var dataCell = new Border
                        {
                            BorderBrush = (Brush)new BrushConverter().ConvertFromString("#E5E7EB")!,
                            BorderThickness = new Thickness(0, 0, c < columnsPerRow - 1 ? 1 : 0, !isLastRow ? 1 : 0),
                            Padding = new Thickness(12, 5, 12, 5),
                            MinWidth = 48
                        };

                        dataCell.Child = new System.Windows.Controls.TextBlock
                        {
                            Text = cellText,
                            Style = (Style)Resources["DocBase"],
                            FontSize = 10,
                            Foreground = (Brush)new BrushConverter().ConvertFromString("#1F2937")!,
                            TextAlignment = TextAlignment.Center
                        };

                        Grid.SetColumn(dataCell, c);
                        rowGrid.Children.Add(dataCell);
                    }
                    rowStack.Children.Add(rowGrid);
                }
            }
            else
            {
                if (obsTable.Headers != null && obsTable.Headers.Any())
                {
                    var headerGrid = new Grid { Background = (Brush)new BrushConverter().ConvertFromString("#F3F4F6")! };
                    for (int i = 0; i < obsTable.Headers.Count; i++)
                    {
                        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto, SharedSizeGroup = $"Col_{i}" });
                        var headerCell = new Border
                        {
                            BorderBrush = (Brush)new BrushConverter().ConvertFromString("#E5E7EB")!,
                            BorderThickness = new Thickness(0, 0, i < obsTable.Headers.Count - 1 ? 1 : 0, 1),
                            Padding = new Thickness(14, 6, 14, 6),
                            MinWidth = 80
                        };

                        headerCell.Child = new System.Windows.Controls.TextBlock
                        {
                            Text = obsTable.Headers[i],
                            Style = (Style)Resources["DocBase"],
                            FontSize = 11,
                            FontWeight = FontWeights.Bold,
                            Foreground = (Brush)new BrushConverter().ConvertFromString("#1F2937")!,
                            TextAlignment = TextAlignment.Center
                        };

                        Grid.SetColumn(headerCell, i);
                        headerGrid.Children.Add(headerCell);
                    }
                    rowStack.Children.Add(headerGrid);
                }

                if (obsTable.MatrixRows != null && obsTable.MatrixRows.Any())
                {
                    for (int rIndex = 0; rIndex < obsTable.MatrixRows.Count; rIndex++)
                    {
                        var rowData = obsTable.MatrixRows[rIndex];
                        var isEven = rIndex % 2 == 0;
                        var rowGrid = new Grid
                        {
                            Background = (Brush)new BrushConverter().ConvertFromString(isEven ? "#FFFFFF" : "#F9FAFB")!
                        };

                        for (int cIndex = 0; cIndex < rowData.Count; cIndex++)
                        {
                            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto, SharedSizeGroup = $"Col_{cIndex}" });
                            var dataCell = new Border
                            {
                                BorderBrush = (Brush)new BrushConverter().ConvertFromString("#E5E7EB")!,
                                BorderThickness = new Thickness(0, 0, cIndex < rowData.Count - 1 ? 1 : 0, rIndex < obsTable.MatrixRows.Count - 1 ? 1 : 0),
                                Padding = new Thickness(14, 5, 14, 5)
                            };

                            dataCell.Child = new System.Windows.Controls.TextBlock
                            {
                                Text = rowData[cIndex],
                                Style = (Style)Resources["DocBase"],
                                FontSize = 10.5,
                                Foreground = (Brush)new BrushConverter().ConvertFromString("#374151")!,
                                TextAlignment = TextAlignment.Center
                            };

                            Grid.SetColumn(dataCell, cIndex);
                            rowGrid.Children.Add(dataCell);
                        }
                        rowStack.Children.Add(rowGrid);
                    }
                }
            }

            matrixBorder.Child = rowStack;
            tableContainer.Children.Add(matrixBorder);
            return tableContainer;
        }

        // =========================================================================
        // HEADERS, METADATA & UTILITIES
        // =========================================================================

        private UIElement CreateFullHeaderUI(ReportModel model)
        {
            var m = model.Metadata;
            var container = new StackPanel();

            var topGrid = new Grid { Margin = new Thickness(0, 0, 0, 16) };
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var titleBox = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Top,
                HorizontalAlignment = HorizontalAlignment.Left
            };

            if (!string.IsNullOrEmpty(m.OrganizationName))
            {
                titleBox.Children.Add(new System.Windows.Controls.TextBlock
                {
                    Text = m.OrganizationName,
                    FontSize = 20,
                    FontWeight = FontWeights.Bold,
                    Foreground = (Brush)new BrushConverter().ConvertFromString("#111827")!,
                    Margin = new Thickness(0, 0, 0, 2)
                });
            }

            if (!string.IsNullOrEmpty(m.DepartmentName))
            {
                titleBox.Children.Add(new System.Windows.Controls.TextBlock
                {
                    Text = m.DepartmentName,
                    FontSize = 15,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = (Brush)new BrushConverter().ConvertFromString("#4B5563")!,
                    Margin = new Thickness(0, 0, 0, 2)
                });
            }

            string studyTitle = !string.IsNullOrEmpty(model.StudyName) ? model.StudyName : m.StudyName;
            if (!string.IsNullOrEmpty(studyTitle))
            {
                titleBox.Children.Add(new System.Windows.Controls.TextBlock
                {
                    Text = studyTitle,
                    FontSize = 12,
                    FontWeight = FontWeights.Medium,
                    Foreground = (Brush)new BrushConverter().ConvertFromString("#6B7280")!,
                    Margin = new Thickness(0, 2, 0, 0)
                });
            }

            Grid.SetColumn(titleBox, 0);
            topGrid.Children.Add(titleBox);

            if (ViewModel.CorporateLogo != null)
            {
                var img = new Image
                {
                    Height = 80,
                    MaxWidth = 220,
                    Source = ViewModel.CorporateLogo,
                    Stretch = Stretch.Uniform,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(24, 0, 0, 0)
                };
                Grid.SetColumn(img, 1);
                topGrid.Children.Add(img);
            }

            container.Children.Add(topGrid);

            container.Children.Add(new Separator { Style = (Style)Resources["HRuleHeavy"], Margin = new Thickness(0, 0, 0, 4) });

            var pageBar = new Grid { Margin = new Thickness(0, 2, 0, 2) };
            var pText = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            pText.Children.Add(new System.Windows.Controls.TextBlock { Text = LocalizedResourceHelper.GetString("Rep_Hdr_Page"), Style = (Style)Resources["DocBase"], FontSize = 11, Foreground = Brushes.DimGray });
            pText.Children.Add(new System.Windows.Controls.TextBlock { Tag = "CurrentPage", Text = "1", Style = (Style)Resources["DocBase"], FontSize = 11, Foreground = Brushes.DimGray });
            pText.Children.Add(new System.Windows.Controls.TextBlock { Text = LocalizedResourceHelper.GetString("Rep_Hdr_Of"), Style = (Style)Resources["DocBase"], FontSize = 11, Foreground = Brushes.DimGray });
            pText.Children.Add(new System.Windows.Controls.TextBlock { Tag = "TotalPages", Text = "1", Style = (Style)Resources["DocBase"], FontSize = 11, Foreground = Brushes.DimGray });
            pageBar.Children.Add(pText);
            container.Children.Add(pageBar);

            container.Children.Add(new Separator { Style = (Style)Resources["HRuleHeavy"], Margin = new Thickness(0, 4, 0, 16) });

            container.Children.Add(new System.Windows.Controls.TextBlock
            {
                Text = LocalizedResourceHelper.GetString("Rep_Sec_GeneralDetails").ToUpper(),
                Style = (Style)Resources["SectionTitle"]
            });
            container.Children.Add(new Separator { Style = (Style)Resources["HRule"], Margin = new Thickness(0, 4, 0, 8) });

            string rawState = GetPropertyValue(m, "State", "");
            string stateValue = string.IsNullOrWhiteSpace(rawState) || rawState.Equals("Completed", StringComparison.OrdinalIgnoreCase)
                ? LocalizedResourceHelper.GetString("Rep_Meta_StateCompleted")
                : rawState;

            var genGrid = CreateMetadataGrid();
            AddMetaRow(genGrid, 0,
                LocalizedResourceHelper.GetString("Rep_Meta_Organization"), m.OrganizationName ?? "",
                LocalizedResourceHelper.GetString("Rep_Meta_Project"), m.Project ?? "");
            AddMetaRow(genGrid, 1,
                LocalizedResourceHelper.GetString("Rep_Meta_Department"), m.DepartmentName ?? "",
                LocalizedResourceHelper.GetString("Rep_Meta_StudyDate"), m.StudyDate != default ? m.StudyDate.ToString("g") : "");
            AddMetaRow(genGrid, 2,
                LocalizedResourceHelper.GetString("Rep_Meta_StudyName"), studyTitle ?? "",
                LocalizedResourceHelper.GetString("Rep_Meta_StudyType"), m.StudyType ?? "");
            AddMetaRow(genGrid, 3,
                LocalizedResourceHelper.GetString("Rep_Meta_Responsible"), m.Responsible ?? "",
                LocalizedResourceHelper.GetString("Rep_Meta_State"), stateValue);

            container.Children.Add(genGrid);
            container.Children.Add(new Separator { Style = (Style)Resources["HRuleHeavy"], Margin = new Thickness(0, 12, 0, 16) });

            container.Children.Add(new System.Windows.Controls.TextBlock
            {
                Text = LocalizedResourceHelper.GetString("Rep_Sec_TechnicalParams").ToUpper(),
                Style = (Style)Resources["SectionTitle"]
            });
            container.Children.Add(new Separator { Style = (Style)Resources["HRule"], Margin = new Thickness(0, 4, 0, 8) });

            var techGrid = CreateMetadataGrid();
            AddMetaRow(techGrid, 0,
                LocalizedResourceHelper.GetString("Rep_Meta_PrimaryInstrument"), GetPropertyValue(m, "Instrument1", ""),
                LocalizedResourceHelper.GetString("Rep_Meta_Units"), GetPropertyValue(m, "Units", ""));
            AddMetaRow(techGrid, 1,
                LocalizedResourceHelper.GetString("Rep_Meta_Resolution"), GetPropertyValue(m, "Resolution1", ""),
                LocalizedResourceHelper.GetString("Rep_Meta_Characteristic"), GetPropertyValue(m, "Characteristic", ""));

            container.Children.Add(techGrid);
            container.Children.Add(new Separator { Style = (Style)Resources["HRule"], Margin = new Thickness(0, 12, 0, 12) });

            var notesText = GetPropertyValue(m, "Notes", "");
            var notesPanel = new StackPanel { Margin = new Thickness(0, 4, 0, 8) };
            notesPanel.Children.Add(new System.Windows.Controls.TextBlock
            {
                Text = LocalizedResourceHelper.GetString("Rep_Fmt_StudyNotes", notesText),
                Style = (Style)Resources["DocBase"],
                FontSize = 11,
                Foreground = (Brush)new BrushConverter().ConvertFromString("#374151")!
            });
            container.Children.Add(notesPanel);

            container.Children.Add(new Separator { Style = (Style)Resources["HRuleHeavy"], Margin = new Thickness(0, 4, 0, 16) });

            return container;
        }

        private static Grid CreateMetadataGrid()
        {
            var grid = new Grid { Margin = new Thickness(0, 2, 0, 4) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(20) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            return grid;
        }

        private static string GetPropertyValue(object obj, string propertyName, string defaultValue = "")
        {
            var prop = obj.GetType().GetProperty(propertyName);
            if (prop != null)
            {
                var val = prop.GetValue(obj, null);
                if (val != null) return val.ToString()!;
            }
            return defaultValue;
        }

        private UIElement CreateSubHeaderUI(ReportModel model)
        {
            var container = new StackPanel();
            var pageBar = new Grid { Margin = new Thickness(0, 0, 0, 4) };
            pageBar.Children.Add(new System.Windows.Controls.TextBlock
            {
                Text = LocalizedResourceHelper.GetString("Rep_Fmt_Continuation", model.StudyName),
                Style = (Style)Resources["DocBase"],
                FontSize = 11,
                Foreground = Brushes.DimGray,
                HorizontalAlignment = HorizontalAlignment.Left
            });

            var pText = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            pText.Children.Add(new System.Windows.Controls.TextBlock { Text = LocalizedResourceHelper.GetString("Rep_Hdr_Page"), Style = (Style)Resources["DocBase"], FontSize = 11, Foreground = Brushes.DimGray });
            pText.Children.Add(new System.Windows.Controls.TextBlock { Tag = "CurrentPage", Text = "1", Style = (Style)Resources["DocBase"], FontSize = 11, Foreground = Brushes.DimGray });
            pText.Children.Add(new System.Windows.Controls.TextBlock { Text = LocalizedResourceHelper.GetString("Rep_Hdr_Of"), Style = (Style)Resources["DocBase"], FontSize = 11, Foreground = Brushes.DimGray });
            pText.Children.Add(new System.Windows.Controls.TextBlock { Tag = "TotalPages", Text = "1", Style = (Style)Resources["DocBase"], FontSize = 11, Foreground = Brushes.DimGray });
            pageBar.Children.Add(pText);

            container.Children.Add(pageBar);
            container.Children.Add(new Separator { Style = (Style)Resources["HRuleHeavy"], Margin = new Thickness(0, 2, 0, 14) });
            return container;
        }

        private static StackPanel CreatePageCanvas()
        {
            return new StackPanel
            {
                Width = UsableWidth,
                Margin = new Thickness(MarginX, MarginYTop, MarginX, MarginYBottom)
            };
        }

        private static double MeasureElementHeight(UIElement element)
        {
            element.Measure(new Size(UsableWidth, double.PositiveInfinity));
            return element.DesiredSize.Height;
        }

        private static void AddMetaRow(Grid grid, int row, string l1, string v1, string l2, string v2)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var t1 = new System.Windows.Controls.TextBlock { Text = l1, Style = (Style)Application.Current.Resources["DocLabel"] };
            var t2 = new System.Windows.Controls.TextBlock { Text = v1, Style = (Style)Application.Current.Resources["DocValue"] };
            var t3 = new System.Windows.Controls.TextBlock { Text = l2, Style = (Style)Application.Current.Resources["DocLabel"] };
            var t4 = new System.Windows.Controls.TextBlock { Text = v2, Style = (Style)Application.Current.Resources["DocValue"] };

            Grid.SetRow(t1, row); Grid.SetColumn(t1, 0);
            Grid.SetRow(t2, row); Grid.SetColumn(t2, 1);
            Grid.SetRow(t3, row); Grid.SetColumn(t3, 3);
            Grid.SetRow(t4, row); Grid.SetColumn(t4, 4);

            grid.Children.Add(t1); grid.Children.Add(t2);
            grid.Children.Add(t3); grid.Children.Add(t4);
        }

        private void UpdatePageNumbers(DependencyObject parent, int current, int total)
        {
            int count = VisualTreeHelper.GetChildrenCount(parent);
            for (int i = 0; i < count; i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is System.Windows.Controls.TextBlock tb && tb.Tag is string tag)
                {
                    if (tag == "CurrentPage") tb.Text = current.ToString();
                    if (tag == "TotalPages") tb.Text = total.ToString();
                }
                UpdatePageNumbers(child, current, total);
            }
        }

        private static BitmapImage ToImage(byte[] bytes)
        {
            using var ms = new MemoryStream(bytes);
            var img = new BitmapImage();
            img.BeginInit();
            img.CacheOption = BitmapCacheOption.OnLoad;
            img.StreamSource = ms;
            img.EndInit();
            img.Freeze();
            return img;
        }

        private void RenderPaginatedDocument()
        {
            PagesHost.Children.Clear();
            var previewPages = BuildReportPages();

            foreach (var pageCanvas in previewPages)
            {
                var pageBorder = new Border
                {
                    Width = PageWidth,
                    Height = PageHeight,
                    Background = Brushes.White,
                    Margin = new Thickness(0, 0, 0, 24),
                    Effect = new DropShadowEffect
                    {
                        BlurRadius = 12,
                        ShadowDepth = 3,
                        Direction = 270,
                        Color = Color.FromArgb(60, 0, 0, 0)
                    },
                    Child = pageCanvas
                };

                PagesHost.Children.Add(pageBorder);
            }
        }

        private void PrintReportDocument()
        {
            var dialog = new PrintDialog();
            if (dialog.ShowDialog() != true) return;

            var fixedDocument = new FixedDocument();
            var printPages = BuildReportPages();

            foreach (var pageCanvas in printPages)
            {
                var fixedPage = new FixedPage
                {
                    Width = PageWidth,
                    Height = PageHeight
                };

                fixedPage.Children.Add(pageCanvas);

                var pageContent = new PageContent();
                ((IAddChild)pageContent).AddChild(fixedPage);
                fixedDocument.Pages.Add(pageContent);
            }

            dialog.PrintDocument(
                fixedDocument.DocumentPaginator,
                LocalizedResourceHelper.GetString("Rep_Print_DocumentName"));
        }

        private UIElement BuildDefenseLineUI(string line)
        {
            string trimmed = line.Trim();

            // Section Tag headers (all-caps headers like STATISTICAL ANALYSIS, OPERATIONAL MEASUREMENT CONTEXT, etc.)
            bool isTagHeader = trimmed.Length > 2
                && trimmed == trimmed.ToUpperInvariant()
                && !trimmed.StartsWith("-")
                && !trimmed.StartsWith("*");

            if (isTagHeader)
            {
                return new System.Windows.Controls.TextBlock
                {
                    Text = trimmed,
                    Style = (Style)Resources["DocBase"],
                    FontSize = 12,
                    FontWeight = FontWeights.Bold,
                    Foreground = (Brush)new BrushConverter().ConvertFromString("#1B7F46")!,
                    Margin = new Thickness(0, 10, 0, 3),
                    TextWrapping = TextWrapping.Wrap
                };
            }

            // Subheaders: Resumen / Citación normativa / Análisis de relación
            if (trimmed.Equals("Resumen", StringComparison.OrdinalIgnoreCase) ||
                trimmed.Equals("Citación normativa", StringComparison.OrdinalIgnoreCase) ||
                trimmed.Equals("Análisis de relación", StringComparison.OrdinalIgnoreCase))
            {
                return new System.Windows.Controls.TextBlock
                {
                    Text = trimmed,
                    Style = (Style)Resources["DocBase"],
                    FontSize = 11,
                    FontStyle = FontStyles.Italic,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = (Brush)new BrushConverter().ConvertFromString("#4B5563")!,
                    Margin = new Thickness(0, 4, 0, 2),
                    TextWrapping = TextWrapping.Wrap
                };
            }

            // Bold normative citations (- Standard: ... | Clause: ...)
            if (trimmed.StartsWith("- Standard:", StringComparison.OrdinalIgnoreCase))
            {
                return new System.Windows.Controls.TextBlock
                {
                    Text = trimmed,
                    Style = (Style)Resources["DocBase"],
                    FontSize = 11,
                    FontWeight = FontWeights.Bold,
                    Foreground = (Brush)new BrushConverter().ConvertFromString("#111827")!,
                    Margin = new Thickness(10, 1, 0, 3),
                    TextWrapping = TextWrapping.Wrap
                };
            }

            // Standard paragraphs & relationship analysis bullets
            bool isBullet = trimmed.StartsWith("-") || trimmed.StartsWith("*");
            return new System.Windows.Controls.TextBlock
            {
                Text = trimmed,
                Style = (Style)Resources["DocBase"],
                FontSize = 11,
                Foreground = (Brush)new BrushConverter().ConvertFromString("#1F2937")!,
                Margin = new Thickness(isBullet ? 10 : 0, 1, 0, 4),
                TextWrapping = TextWrapping.Wrap
            };
        }

        private UIElement BuildSignatureBlockUI(NormRelationBlock normBlock)
        {
            var container = new Border
            {
                Margin = new Thickness(0, 18, 0, 8),
                Padding = new Thickness(0, 12, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Center
            };

            var stack = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                MinWidth = 240
            };

            // Signature image (if uploaded)
            if (normBlock.SignatureImageBytes != null && normBlock.SignatureImageBytes.Length > 0)
            {
                var sigImage = new Image
                {
                    Source = ToImage(normBlock.SignatureImageBytes),
                    MaxHeight = 64,
                    MaxWidth = 200,
                    Stretch = Stretch.Uniform,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 0, 0, 4)
                };
                RenderOptions.SetBitmapScalingMode(sigImage, BitmapScalingMode.HighQuality);
                stack.Children.Add(sigImage);
            }

            // Signature line
            stack.Children.Add(new Border
            {
                Height = 1,
                Width = 220,
                Background = (Brush)new BrushConverter().ConvertFromString("#374151")!,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 2, 0, 4)
            });

            // Approver name (if entered)
            if (!string.IsNullOrWhiteSpace(normBlock.ApproverName))
            {
                stack.Children.Add(new System.Windows.Controls.TextBlock
                {
                    Text = normBlock.ApproverName,
                    Style = (Style)Resources["DocBase"],
                    FontSize = 11.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = (Brush)new BrushConverter().ConvertFromString("#111827")!,
                    TextAlignment = TextAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Center
                });
            }

            stack.Children.Add(new System.Windows.Controls.TextBlock
            {
                Text = "Approved By",
                Style = (Style)Resources["DocBase"],
                FontSize = 9.5,
                Foreground = (Brush)new BrushConverter().ConvertFromString("#6B7280")!,
                TextAlignment = TextAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 1, 0, 0)
            });

            container.Child = stack;
            return container;
        }
    }
}