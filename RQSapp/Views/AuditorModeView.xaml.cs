using Microsoft.Win32;
using RQSapp.Helpers;
using RQSapp.Models;
using RQSapp.Resources.Languages;
using RQSapp.ViewModels;
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace RQSapp.Views
{
    public partial class AuditorModeView : Window
    {
        private readonly AuditorModeViewModel _viewModel;
        private readonly Dictionary<string, Paragraph> _sectionParagraphMap = new();
        private readonly Dictionary<IsoParagraph, Paragraph> _paragraphMap = new();
        private readonly List<Paragraph> _highlightedParagraphs = new();
        private bool _isWebViewInitialized;

        private Uri _loopVideoUri;
        private bool _isPlayingUploadingStage;
        private bool _isStageAnimationActive;

        public AuditorModeView()
        {
            InitializeComponent();

            _viewModel = new AuditorModeViewModel();
            DataContext = _viewModel;

            WireViewModelEvents();

            CmbNormLanguage.ItemsSource = _viewModel.NormLanguages;
            CmbNormLanguage.SelectedItem = _viewModel.NormLanguage;

            RebuildSavedCards();
        }

        private void WireViewModelEvents()
        {
            _viewModel.PropertyChanged += ViewModel_PropertyChanged;
            _viewModel.SavedNorms.CollectionChanged += SavedNorms_CollectionChanged;

            _viewModel.PdfLoadRequested += async (pdfPath) => await LoadPdfInWebViewAsync(pdfPath);
            _viewModel.DocumentExtracted += RenderDocumentHierarchy;
            _viewModel.ReviewPointChanged += HighlightReviewPointInView;
            _viewModel.SyncFromViewRequested += SyncViewInputsToViewModel;
            _viewModel.FocusApproverRequested += () => TxtApproverName.Focus();

            _viewModel.StageAnimationStarted += OnStageAnimationStarted;
            _viewModel.StageAnimationStopRequested += OnStageAnimationStopRequestedAsync;
        }

        private void ViewModel_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            switch (e.PropertyName)
            {
                case nameof(AuditorModeViewModel.ExtractButtonText):
                    BtnExtract.Content = _viewModel.ExtractButtonText;
                    break;
                case nameof(AuditorModeViewModel.IsExtractEnabled):
                    BtnExtract.IsEnabled = _viewModel.IsExtractEnabled;
                    break;
                case nameof(AuditorModeViewModel.IsSaveEnabled):
                    BtnSave.IsEnabled = _viewModel.IsSaveEnabled;
                    break;
                case nameof(AuditorModeViewModel.IsDocumentLoaded):
                    DropZoneOverlay.Visibility = _viewModel.IsDocumentLoaded ? Visibility.Collapsed : Visibility.Visible;
                    UploadedViewGrid.Visibility = _viewModel.IsDocumentLoaded ? Visibility.Visible : Visibility.Collapsed;
                    break;
                case nameof(AuditorModeViewModel.IsoCode):
                    if (TxtIsoCode.Text != _viewModel.IsoCode)
                        TxtIsoCode.Text = _viewModel.IsoCode;
                    break;
                case nameof(AuditorModeViewModel.EditionYearText):
                    if (TxtEditionYear.Text != _viewModel.EditionYearText)
                        TxtEditionYear.Text = _viewModel.EditionYearText;
                    break;
                case nameof(AuditorModeViewModel.NormLanguage):
                    if ((string)CmbNormLanguage.SelectedItem != _viewModel.NormLanguage)
                        CmbNormLanguage.SelectedItem = _viewModel.NormLanguage;
                    break;
                case nameof(AuditorModeViewModel.SignatureDisplayName):
                    TxtSignaturePath.Text = _viewModel.SignatureDisplayName;
                    break;
                case nameof(AuditorModeViewModel.ReviewBadgeText):
                    TxtReviewBadge.Text = _viewModel.ReviewBadgeText;
                    break;
                case nameof(AuditorModeViewModel.ReviewStatusText):
                    TxtReviewStatus.Text = _viewModel.ReviewStatusText;
                    break;
                case nameof(AuditorModeViewModel.LeftHeaderText):
                    TxtLeftHeader.Text = _viewModel.LeftHeaderText;
                    break;
                case nameof(AuditorModeViewModel.RightHeaderText):
                    TxtRightHeader.Text = _viewModel.RightHeaderText;
                    break;
                case nameof(AuditorModeViewModel.CanGoPrevious):
                    BtnPrevious.IsEnabled = _viewModel.CanGoPrevious;
                    break;
                case nameof(AuditorModeViewModel.CanGoNext):
                    BtnNext.IsEnabled = _viewModel.CanGoNext;
                    break;
            }
        }

        private void SavedNorms_CollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            if (e.Action == NotifyCollectionChangedAction.Reset)
            {
                RebuildSavedCards();
            }
            else if (e.Action == NotifyCollectionChangedAction.Add && e.NewItems != null)
            {
                foreach (SavedNormItem item in e.NewItems)
                {
                    AddPdfCardToSavedList(item);
                }
            }
        }

        private void RebuildSavedCards()
        {
            NormsSavedContainer.Children.Clear();
            foreach (var item in _viewModel.SavedNorms)
            {
                AddPdfCardToSavedList(item);
            }
        }

        // --- Stage Video Animation Controller ---

        private Uri GetWaitVideoUri(string fileNameWithoutExt)
        {
            string fullPath = Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory,
                "Media",
                "WaitVideos",
                $"{fileNameWithoutExt}.mp4");

            return new Uri(fullPath, UriKind.Absolute);
        }

        private void OnStageAnimationStarted(AuditorModeViewModel.StageAnimationType stageType)
        {
            string loopFileName = stageType switch
            {
                AuditorModeViewModel.StageAnimationType.Extraction => "ExtractingStage",
                AuditorModeViewModel.StageAnimationType.Embedding => "NormEmbedder",
                AuditorModeViewModel.StageAnimationType.Drafter => "DrafterStage",
                _ => "ExtractingStage"
            };

            Uri uploadingUri = GetWaitVideoUri("UploadingStage");
            _loopVideoUri = GetWaitVideoUri(loopFileName);

            _isStageAnimationActive = true;
            _isPlayingUploadingStage = true;

            StageVideoOverlay.Visibility = Visibility.Visible;
            var fadeIn = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220));
            StageVideoOverlay.BeginAnimation(UIElement.OpacityProperty, fadeIn);

            if (File.Exists(uploadingUri.LocalPath))
            {
                StageMediaPlayer.Source = uploadingUri;
                StageMediaPlayer.Position = TimeSpan.Zero;
                StageMediaPlayer.Play();
            }
            else
            {
                _isPlayingUploadingStage = false;
                StartLoopVideo();
            }
        }

        private void StageMediaPlayer_MediaEnded(object sender, RoutedEventArgs e)
        {
            if (!_isStageAnimationActive) return;

            if (_isPlayingUploadingStage)
            {
                _isPlayingUploadingStage = false;
                StartLoopVideo();
            }
            else
            {
                StageMediaPlayer.Position = TimeSpan.Zero;
                StageMediaPlayer.Play();
            }
        }

        private void StageMediaPlayer_MediaFailed(object sender, ExceptionRoutedEventArgs e)
        {
            if (!_isStageAnimationActive) return;

            if (_isPlayingUploadingStage)
            {
                _isPlayingUploadingStage = false;
                StartLoopVideo();
            }
        }

        private void StartLoopVideo()
        {
            if (!_isStageAnimationActive || _loopVideoUri == null) return;

            if (File.Exists(_loopVideoUri.LocalPath))
            {
                StageMediaPlayer.Source = _loopVideoUri;
                StageMediaPlayer.Position = TimeSpan.Zero;
                StageMediaPlayer.Play();
            }
        }

        private async Task OnStageAnimationStopRequestedAsync()
        {
            if (!_isStageAnimationActive) return;

            _isStageAnimationActive = false;
            _isPlayingUploadingStage = false;

            var fadeOutTcs = new TaskCompletionSource<bool>();
            var fadeOut = new DoubleAnimation(StageVideoOverlay.Opacity, 0, TimeSpan.FromMilliseconds(220));
            fadeOut.Completed += (s, e) =>
            {
                StageMediaPlayer.Stop();
                StageMediaPlayer.Source = null;
                StageVideoOverlay.Visibility = Visibility.Collapsed;
                fadeOutTcs.TrySetResult(true);
            };

            StageVideoOverlay.BeginAnimation(UIElement.OpacityProperty, fadeOut);
            await fadeOutTcs.Task;
        }

        // --- UI Event Handlers ---

        private void TxtIsoCode_TextChanged(object sender, TextChangedEventArgs e)
        {
            _viewModel.IsoCode = TxtIsoCode.Text;
        }

        private void TxtEditionYear_TextChanged(object sender, TextChangedEventArgs e)
        {
            _viewModel.EditionYearText = TxtEditionYear.Text;
        }

        private void CmbNormLanguage_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (CmbNormLanguage.SelectedItem is string langCode)
            {
                _viewModel.NormLanguage = langCode;
            }
        }

        private void TxtApproverName_TextChanged(object sender, TextChangedEventArgs e)
        {
            _viewModel.ApproverName = TxtApproverName.Text;
        }

        private void BtnAddNorm_Click(object sender, RoutedEventArgs e)
        {
            OpenFileDialog openFileDialog = new OpenFileDialog
            {
                Filter = "PDF Files (*.pdf)|*.pdf",
                Multiselect = false
            };

            if (openFileDialog.ShowDialog() == true)
            {
                _viewModel.LoadPdf(openFileDialog.FileName);
            }
        }

        private void DropZoneContainer_PreviewDragOver(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effects = DragDropEffects.Copy;
                e.Handled = true;
            }
        }

        private void DropZoneContainer_Drop(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);
                if (files.Length > 0 && Path.GetExtension(files[0]).Equals(".pdf", StringComparison.OrdinalIgnoreCase))
                {
                    _viewModel.LoadPdf(files[0]);
                }
            }
        }

        private void BtnUploadSignature_Click(object sender, RoutedEventArgs e)
        {
            OpenFileDialog openFileDialog = new OpenFileDialog
            {
                Filter = "Image Files (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg",
                Multiselect = false
            };

            if (openFileDialog.ShowDialog() == true)
            {
                _viewModel.SetSignatureFile(openFileDialog.FileName);
            }
        }

        private void BtnNext_Click(object sender, RoutedEventArgs e) => _viewModel.NextReviewPoint();
        private void BtnPrevious_Click(object sender, RoutedEventArgs e) => _viewModel.PreviousReviewPoint();
        private async void BtnExtract_Click(object sender, RoutedEventArgs e) => await _viewModel.ExecuteExtractOrTagAsync();
        private async void BtnSave_Click(object sender, RoutedEventArgs e) => await _viewModel.SaveAsync();

        // --- Saved Norm UI Cards ---

        private void AddPdfCardToSavedList(SavedNormItem item)
        {
            Border card = new Border
            {
                Width = 85,
                Height = 95,
                Margin = new Thickness(0, 0, 8, 0),
                Background = Brushes.White,
                BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#DDDDDD")),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(4),
                Cursor = System.Windows.Input.Cursors.Hand,
                Tag = item
            };

            Grid cardGrid = new Grid();
            Grid contentGrid = new Grid();
            contentGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            contentGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            string iconGlyph = item.IsVault ? "🛡️" : (item.IsJson ? "📑" : "📄");
            string iconHex = item.IsVault ? "#1B7F46" : (item.IsJson ? "#0066CC" : "#CC0000");

            TextBlock icon = new TextBlock
            {
                Text = iconGlyph,
                FontSize = 28,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(iconHex))
            };
            Grid.SetRow(icon, 0);

            TextBlock label = new TextBlock
            {
                Text = item.DisplayName,
                FontSize = 10,
                Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#333333")),
                TextTrimming = TextTrimming.CharacterEllipsis,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(2, 2, 2, 0),
                ToolTip = item.DisplayName
            };
            Grid.SetRow(label, 1);

            contentGrid.Children.Add(icon);
            contentGrid.Children.Add(label);

            Button btnDelete = new Button
            {
                Content = "✕",
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                Width = 18,
                Height = 18,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 0, 2, 0),
                Background = Brushes.Transparent,
                Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#888888")),
                Style = null,
                Padding = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = "Remove norm"
            };

            btnDelete.MouseEnter += (s, e) => btnDelete.Foreground = Brushes.Red;
            btnDelete.MouseLeave += (s, e) => btnDelete.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#888888"));

            btnDelete.Click += (s, e) =>
            {
                e.Handled = true;
                RemoveNormCardWithAnimation(card, item);
            };

            cardGrid.Children.Add(contentGrid);
            cardGrid.Children.Add(btnDelete);
            card.Child = cardGrid;

            card.MouseDown += (s, e) =>
            {
                if (e.LeftButton == System.Windows.Input.MouseButtonState.Pressed)
                {
                    if (item.IsVault)
                    {
                        var infoWin = new NotificationWindow(
                            title: LocalizedResourceHelper.GetString("Notif_Aud_IsoVaultReady_Title"),
                            message1: string.Format(
                                LocalizedResourceHelper.GetString("Notif_Aud_IsoVaultReady_Msg1"),
                                item.FilePath),
                            type: NotificationType.Informative,
                            actionButtonText: LocalizedResourceHelper.GetString("Notif_Btn_Close")
                        );
                        infoWin.Owner = this;
                        infoWin.ShowDialog();
                    }
                    else if (!item.IsJson)
                    {
                        _viewModel.LoadPdf(item.FilePath);
                    }
                    else
                    {
                        var jsonWin = new NotificationWindow(
                            title: LocalizedResourceHelper.GetString("Notif_Aud_SavedJson_Title"),
                            message1: string.Format(
                                LocalizedResourceHelper.GetString("Notif_Aud_SavedJson_Msg1"),
                                item.FilePath),
                            type: NotificationType.Informative,
                            actionButtonText: LocalizedResourceHelper.GetString("Notif_Btn_Close")
                        );
                        jsonWin.Owner = this;
                        jsonWin.ShowDialog();
                    }
                }
            };

            NormsSavedContainer.Children.Add(card);
        }

        private void RemoveNormCardWithAnimation(Border card, SavedNormItem item)
        {
            var confirmWin = new NotificationWindow(
                title: LocalizedResourceHelper.GetString("Notif_Aud_RemoveNorm_Title"),
                message1: string.Format(
                    LocalizedResourceHelper.GetString("Notif_Aud_RemoveNorm_Msg1"),
                    Path.GetFileName(item.FilePath)),
                type: NotificationType.Warning,
                showCancelButton: true
            );
            confirmWin.Owner = this;

            if (confirmWin.ShowDialog() == true)
            {
                var fadeAnimation = new DoubleAnimation
                {
                    From = 1.0,
                    To = 0.0,
                    Duration = TimeSpan.FromMilliseconds(200)
                };

                fadeAnimation.Completed += (s, e) =>
                {
                    NormsSavedContainer.Children.Remove(card);
                    _viewModel.DeleteSavedNorm(item);
                };

                card.BeginAnimation(UIElement.OpacityProperty, fadeAnimation);
            }
        }

        // --- WebView2 PDF Viewer & Highlighting ---

        private async Task LoadPdfInWebViewAsync(string originalFilePath)
        {
            try
            {
                await EnsureWebViewInitializedAsync();

                string pdfJsPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", "pdfjs");
                string tempFolder = Path.Combine(pdfJsPath, "temp");
                Directory.CreateDirectory(tempFolder);

                string tempFileName = $"doc_{Guid.NewGuid():N}.pdf";
                string tempDestinationPath = Path.Combine(tempFolder, tempFileName);
                File.Copy(originalFilePath, tempDestinationPath, overwrite: true);

                _ = Task.Run(() => CleanupTempPdfFiles(tempFolder, tempFileName));

                string viewerUrl = $"http://assets.local/web/viewer.html?file=http://assets.local/temp/{tempFileName}";
                PdfViewer.CoreWebView2.Navigate(viewerUrl);

                TxtExtractedContent.Document.Blocks.Clear();
                TxtExtractedContent.Document.Blocks.Add(
                    new Paragraph(new Run($"Loaded from:\n{originalFilePath}"))
                );
            }
            catch (Exception ex)
            {
                var errWin = new NotificationWindow(
                    title: LocalizedResourceHelper.GetString("Notif_Aud_Ex_LoadPdf_Title"),
                    message1: string.Format(
                        LocalizedResourceHelper.GetString("Notif_Aud_LoadPdfWebView_Msg1"),
                        ex.Message),
                    type: NotificationType.Destructive,
                    actionButtonText: LocalizedResourceHelper.GetString("Notif_Btn_Close")
                );
                errWin.Owner = this;
                errWin.ShowDialog();
            }
        }

        private void CleanupTempPdfFiles(string tempFolder, string currentActiveFile)
        {
            try
            {
                DirectoryInfo dir = new DirectoryInfo(tempFolder);
                foreach (FileInfo file in dir.GetFiles("doc_*.pdf"))
                {
                    if (!file.Name.Equals(currentActiveFile, StringComparison.OrdinalIgnoreCase))
                    {
                        try { file.Delete(); } catch { }
                    }
                }
            }
            catch { }
        }

        private async Task EnsureWebViewInitializedAsync()
        {
            if (_isWebViewInitialized) return;

            await PdfViewer.EnsureCoreWebView2Async();

            string pdfJsPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", "pdfjs");
            string tempFolder = Path.Combine(pdfJsPath, "temp");
            Directory.CreateDirectory(tempFolder);

            PdfViewer.CoreWebView2.SetVirtualHostNameToFolderMapping(
                "assets.local",
                pdfJsPath,
                Microsoft.Web.WebView2.Core.CoreWebView2HostResourceAccessKind.Allow
            );

            _isWebViewInitialized = true;
        }

        private void ApplyHighlight(Paragraph paragraph, Brush brush)
        {
            if (paragraph == null) return;
            paragraph.Background = brush;
            if (!_highlightedParagraphs.Contains(paragraph))
            {
                _highlightedParagraphs.Add(paragraph);
            }
        }

        private void HighlightReviewPointInView(ReviewPoint currentPoint)
        {
            foreach (var p in _highlightedParagraphs)
            {
                p.Background = Brushes.Transparent;
            }
            _highlightedParagraphs.Clear();

            var primaryHighlight = new SolidColorBrush(Color.FromArgb(110, 255, 235, 59));
            var contextTint = new SolidColorBrush(Color.FromArgb(45, 33, 150, 243));

            if (currentPoint.CheckType == ReviewPointType.HierarchyNesting)
            {
                if (currentPoint.AncestorSectionIds != null)
                {
                    foreach (var ancestorId in currentPoint.AncestorSectionIds)
                    {
                        if (_sectionParagraphMap.TryGetValue(ancestorId, out Paragraph ancestorPara))
                        {
                            ApplyHighlight(ancestorPara, contextTint);
                        }
                    }
                }

                if (_sectionParagraphMap.TryGetValue(currentPoint.SectionId, out Paragraph targetSectionPara))
                {
                    ApplyHighlight(targetSectionPara, primaryHighlight);
                    targetSectionPara.BringIntoView();
                }
            }
            else if (currentPoint.CheckType == ReviewPointType.BoundaryAttachment)
            {
                if (_sectionParagraphMap.TryGetValue(currentPoint.SectionId, out Paragraph ownerHeader))
                {
                    ApplyHighlight(ownerHeader, contextTint);
                }

                if (currentPoint.TargetParagraph != null &&
                    _paragraphMap.TryGetValue(currentPoint.TargetParagraph, out Paragraph boundaryPara))
                {
                    ApplyHighlight(boundaryPara, primaryHighlight);
                    boundaryPara.BringIntoView();
                }
                else if (ownerHeader != null)
                {
                    ApplyHighlight(ownerHeader, primaryHighlight);
                    ownerHeader.BringIntoView();
                }
            }
            else
            {
                if (currentPoint.TargetParagraph != null &&
                    _paragraphMap.TryGetValue(currentPoint.TargetParagraph, out Paragraph targetPara))
                {
                    ApplyHighlight(targetPara, primaryHighlight);
                    targetPara.BringIntoView();
                }
                else if (_sectionParagraphMap.TryGetValue(currentPoint.SectionId, out Paragraph targetSectionPara))
                {
                    ApplyHighlight(targetSectionPara, primaryHighlight);
                    targetSectionPara.BringIntoView();
                }
            }

            NavigateToPageAndHighlight(currentPoint.PageNumber, currentPoint.BBoxes);
        }

        private async void NavigateToPageAndHighlight(int pageNum, List<List<double>> bboxes)
        {
            if (string.IsNullOrEmpty(_viewModel.CurrentPdfPath) || PdfViewer.CoreWebView2 == null) return;

            string jsonBBoxes = JsonSerializer.Serialize(bboxes ?? new());

            string script = $@"
    (function() {{
        var targetPage = {pageNum};
        var bboxes = {jsonBBoxes};

        function removeHighlights() {{
            var existing = document.querySelectorAll('.custom-bbox-highlight');
            existing.forEach(function(el) {{ el.remove(); }});
        }}

        function drawHighlightsOnPage(pageView) {{
            removeHighlights();

            if (!bboxes || bboxes.length === 0 || !pageView || !pageView.div) return;

            var viewport = pageView.viewport;
            var container = pageView.div;

            bboxes.forEach(function(bbox) {{
                if (!bbox || bbox.length < 4) return;

                var scale = viewport.scale;
                var left = bbox[0] * scale;
                var top = bbox[1] * scale;
                var width = (bbox[2] - bbox[0]) * scale;
                var height = (bbox[3] - bbox[1]) * scale;

                var highlightDiv = document.createElement('div');
                highlightDiv.className = 'custom-bbox-highlight';
                highlightDiv.style.position = 'absolute';
                highlightDiv.style.left = left + 'px';
                highlightDiv.style.top = top + 'px';
                highlightDiv.style.width = width + 'px';
                highlightDiv.style.height = height + 'px';
                highlightDiv.style.backgroundColor = 'rgba(255, 235, 59, 0.5)';
                highlightDiv.style.border = '1px solid #fbc02d';
                highlightDiv.style.boxSizing = 'border-box';
                highlightDiv.style.pointerEvents = 'none';
                highlightDiv.style.zIndex = '100';

                container.appendChild(highlightDiv);
            }});

            container.scrollIntoView({{ behavior: 'smooth', block: 'center' }});
        }}

        function executeHighlightProcess() {{
            if (typeof PDFViewerApplication === 'undefined' || !PDFViewerApplication.pdfViewer) return;

            PDFViewerApplication.page = targetPage;

            var pageIndex = targetPage - 1;
            var pageView = PDFViewerApplication.pdfViewer.getPageView(pageIndex);

            if (!pageView || !pageView.div) {{
                setTimeout(executeHighlightProcess, 100);
                return;
            }}

            if (pageView.renderingState === 3) {{
                drawHighlightsOnPage(pageView);
            }} else {{
                var onPageRendered = function(e) {{
                    if (e.pageNumber === targetPage) {{
                        if (PDFViewerApplication.eventBus) {{
                            PDFViewerApplication.eventBus.off('pagerendered', onPageRendered);
                        }}
                        drawHighlightsOnPage(pageView);
                    }}
                }};

                if (PDFViewerApplication.eventBus) {{
                    PDFViewerApplication.eventBus.on('pagerendered', onPageRendered);
                }} else {{
                    setTimeout(function() {{ drawHighlightsOnPage(pageView); }}, 300);
                }}
            }}
        }}

        if (typeof PDFViewerApplication !== 'undefined' && PDFViewerApplication.initializedPromise) {{
            PDFViewerApplication.initializedPromise.then(executeHighlightProcess);
        }} else {{
            executeHighlightProcess();
        }}
    }})();
    ";

            await PdfViewer.CoreWebView2.ExecuteScriptAsync(script);
        }

        // --- FlowDocument Rendering & Syncing ---

        private void RenderDocumentHierarchy(IsoDocument doc)
        {
            TxtExtractedContent.Document.Blocks.Clear();
            _sectionParagraphMap.Clear();
            _paragraphMap.Clear();
            _highlightedParagraphs.Clear();

            if (doc == null) return;

            if (doc.Preamble != null)
            {
                foreach (var preambleItem in doc.Preamble)
                {
                    if (!string.IsNullOrWhiteSpace(preambleItem.Sentence))
                    {
                        Paragraph p = new Paragraph(new Run(preambleItem.Sentence))
                        {
                            Foreground = Brushes.Gray,
                            Margin = new Thickness(0, 0, 0, 8),
                            Tag = preambleItem
                        };
                        _paragraphMap[preambleItem] = p;
                        TxtExtractedContent.Document.Blocks.Add(p);
                    }
                }
            }

            if (doc.Sections != null)
            {
                foreach (var section in doc.Sections)
                {
                    RenderSection(section, indentLevel: 0);
                }
            }
        }

        private void RenderSection(IsoSection section, int indentLevel)
        {
            Thickness indentMargin = new Thickness(indentLevel * 14, 4, 0, 4);

            Paragraph headerParagraph = new Paragraph
            {
                Margin = indentMargin,
                Tag = section,
                Cursor = System.Windows.Input.Cursors.Hand
            };

            Run headerRun = new Run($"{section.Id} {section.Title}")
            {
                FontWeight = FontWeights.Bold,
                FontSize = Math.Max(11, 15 - indentLevel),
                Foreground = (SolidColorBrush)FindResource("AccentColor")
            };

            headerParagraph.Inlines.Add(headerRun);
            headerParagraph.MouseDown += (s, e) => _viewModel.SelectReviewPointBySectionId(section.Id);

            if (!string.IsNullOrEmpty(section.Id) && !_sectionParagraphMap.ContainsKey(section.Id))
            {
                _sectionParagraphMap[section.Id] = headerParagraph;
            }

            TxtExtractedContent.Document.Blocks.Add(headerParagraph);

            if (section.Paragraphs != null)
            {
                foreach (var paragraphItem in section.Paragraphs)
                {
                    if (!string.IsNullOrWhiteSpace(paragraphItem.Sentence))
                    {
                        Paragraph p = new Paragraph(new Run(paragraphItem.Sentence))
                        {
                            Margin = new Thickness(indentLevel * 14 + 10, 2, 0, 4),
                            Foreground = (SolidColorBrush)FindResource("TextPrimary"),
                            FontSize = 11,
                            Tag = paragraphItem
                        };
                        _paragraphMap[paragraphItem] = p;
                        TxtExtractedContent.Document.Blocks.Add(p);
                    }
                }
            }

            if (section.Subsections != null)
            {
                foreach (var sub in section.Subsections)
                {
                    RenderSection(sub, indentLevel + 1);
                }
            }
        }

        private void SyncViewInputsToViewModel()
        {
            _viewModel.ApproverName = TxtApproverName.Text;

            if (_viewModel.LoadedDocument == null) return;

            foreach (var block in TxtExtractedContent.Document.Blocks)
            {
                if (block is Paragraph p && p.Tag != null)
                {
                    string updatedText = new TextRange(p.ContentStart, p.ContentEnd).Text.Trim();

                    if (p.Tag is IsoSection section)
                    {
                        if (!string.IsNullOrEmpty(section.Id) && updatedText.StartsWith(section.Id))
                        {
                            section.Title = updatedText.Substring(section.Id.Length).Trim();
                        }
                        else
                        {
                            section.Title = updatedText;
                        }
                    }
                    else if (p.Tag is IsoParagraph paragraphItem)
                    {
                        paragraphItem.Sentence = updatedText;
                    }
                }
            }
        }
    }
}