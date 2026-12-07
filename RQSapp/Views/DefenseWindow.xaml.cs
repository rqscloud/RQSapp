using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.Win32;
using RQSapp.Core.Cloud;
using RQSapp.Core.Models;
using RQSapp.Core.Studies;
using RQSapp.Helpers;
using RQSapp.Reports;
using RQSapp.Resources.Languages;
using RQSapp.ViewModels;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using TextBlock = System.Windows.Controls.TextBlock;

namespace RQSapp.Views
{
    public partial class DefenseWindow : Window
    {
        public DefenseViewModel ViewModel { get; }

        public LanguageInfo? SelectedLanguage => ViewModel.SelectedLanguage;
        public string GeneratedDefenseText => ViewModel.GeneratedDefenseText;

        private Uri? _loopVideoUri;
        private bool _isPlayingUploadingStage;
        private bool _isStageAnimationActive;

        public DefenseWindow() : this(new AuditDraftPayload(), null) { }

        public NormRelationBlock? IncludedNormRelationBlock { get; private set; }
        public event Action<NormRelationBlock>? NormRelationReady;

        public DefenseWindow(AuditDraftPayload auditPayload, IEnumerable<CorrectiveActionStudy>? availableCapas = null)
        {
            InitializeComponent();

            ViewModel = new DefenseViewModel(
                Ioc.Default.GetRequiredService<ICloudApiManager>(),
                auditPayload,
                availableCapas);
            DataContext = ViewModel;

            BindViewModelEvents();
            LoadSavedPdfsOnStartup();
        }

        private void BindViewModelEvents()
        {
            ViewModel.PayloadUpdated += () =>
            {
                //if (IsLoaded)
                    //ShowAuditPayloadPreview();
            };

            ViewModel.SelectCorrectiveActionRequested += OpenCorrectiveActionSelectionModal;

            ViewModel.StageAnimationStarted += OnStageAnimationStarted;
            ViewModel.StageAnimationStopRequested += OnStageAnimationStopRequestedAsync;

            ViewModel.DraftGenerated += RenderDefenseDraft;

            ViewModel.DefenseIncluded += _ =>
            {
                var block = ViewModel.BuildNormRelationBlock(int.MaxValue);
                IncludedNormRelationBlock = block;
                NormRelationReady?.Invoke(block);

                Close();
            };
        }

        // --- Stage Video Animation Controller ---

        private static Uri GetWaitVideoUri(string fileNameWithoutExt)
        {
            string fullPath = Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory,
                "Media",
                "WaitVideos",
                $"{fileNameWithoutExt}.mp4");

            return new Uri(fullPath, UriKind.Absolute);
        }

        private void OnStageAnimationStarted()
        {
            Uri uploadingUri = GetWaitVideoUri("UploadingStage");
            _loopVideoUri = GetWaitVideoUri("DrafterStage");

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
                ViewModel.DraftStatusText = "Drafting normative analysis...";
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
                ViewModel.DraftStatusText = "Drafting normative analysis...";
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

        private void RenderDefenseDraft(string serverOutput)
        {
            TxtDefenseContent.Document.Blocks.Clear();

            if (string.IsNullOrWhiteSpace(serverOutput))
                return;

            DefenseApiResponse? parsedResponse = null;
            try
            {
                parsedResponse = JsonSerializer.Deserialize<DefenseApiResponse>(serverOutput);
            }
            catch (JsonException)
            {
                // Fallback if serverOutput is already plain text rather than JSON
            }

            if (parsedResponse?.RawOutput == null || parsedResponse.RawOutput.Count == 0)
            {
                TxtDefenseContent.Document.Blocks.Add(new Paragraph(new Run(serverOutput)));
            }
            else
            {
                var accentBrush = TryFindResource("AccentColor") as Brush
                                  ?? new SolidColorBrush((Color)ColorConverter.ConvertFromString("#1B7F46"));
                var primaryBrush = TryFindResource("TextPrimary") as Brush ?? Brushes.Black;
                var secondaryBrush = TryFindResource("TextSecondary") as Brush ?? Brushes.DimGray;

                for (int i = 0; i < parsedResponse.RawOutput.Count; i++)
                {
                    var section = parsedResponse.RawOutput[i];

                    // **Tag**
                    var tagParagraph = new Paragraph
                    {
                        Margin = new Thickness(0, i == 0 ? 0 : 16, 0, 6)
                    };
                    tagParagraph.Inlines.Add(new Bold(new Run(FormatTagName(section.TagName)))
                    {
                        FontSize = 14.5,
                        Foreground = accentBrush
                    });
                    TxtDefenseContent.Document.Blocks.Add(tagParagraph);

                    // *Resumen*
                    if (!string.IsNullOrWhiteSpace(section.InputContext))
                    {
                        TxtDefenseContent.Document.Blocks.Add(CreateItalicSubheader("Resumen", secondaryBrush));

                        var resumenParagraph = new Paragraph
                        {
                            Margin = new Thickness(0, 0, 0, 8),
                            LineHeight = 20
                        };
                        resumenParagraph.Inlines.Add(new Run(section.InputContext.Trim())
                        {
                            Foreground = primaryBrush
                        });
                        TxtDefenseContent.Document.Blocks.Add(resumenParagraph);
                    }

                    // *Citación normativa*
                    if (section.Findings != null && section.Findings.Count > 0)
                    {
                        TxtDefenseContent.Document.Blocks.Add(CreateItalicSubheader("Citación normativa", secondaryBrush));

                        foreach (var finding in section.Findings)
                        {
                            string standard = !string.IsNullOrWhiteSpace(finding.PrimaryNormLabel)
                                ? finding.PrimaryNormLabel.Trim()
                                : finding.NormOrigin.Trim();

                            string clause = !string.IsNullOrWhiteSpace(finding.PrimarySectionId)
                                ? finding.PrimarySectionId.Trim()
                                : finding.SectionOrigin.Trim();

                            string titleSuffix = !string.IsNullOrWhiteSpace(finding.PrimarySectionTitle)
                                ? $" ({finding.PrimarySectionTitle.Trim()})"
                                : string.Empty;

                            string citationLine = $"- Standard: {standard} | Clause: {clause}{titleSuffix}";

                            var citationParagraph = new Paragraph
                            {
                                Margin = new Thickness(8, 0, 0, 4),
                                LineHeight = 19
                            };
                            citationParagraph.Inlines.Add(new Bold(new Run(citationLine))
                            {
                                Foreground = primaryBrush
                            });
                            TxtDefenseContent.Document.Blocks.Add(citationParagraph);
                        }
                    }

                    // *Análisis de relación*
                    if (!string.IsNullOrWhiteSpace(section.RelationshipAnalysis))
                    {
                        TxtDefenseContent.Document.Blocks.Add(CreateItalicSubheader("Análisis de relación", secondaryBrush, topMargin: 4));

                        var lines = section.RelationshipAnalysis
                            .Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries);

                        foreach (var rawLine in lines)
                        {
                            string trimmed = rawLine.Trim();
                            string normalizedLine = trimmed.StartsWith("* ")
                                ? "- " + trimmed[2..]
                                : (trimmed.StartsWith("- ") ? trimmed : $"- {trimmed}");

                            var relParagraph = new Paragraph
                            {
                                Margin = new Thickness(8, 0, 0, 4),
                                LineHeight = 20
                            };
                            relParagraph.Inlines.Add(new Run(normalizedLine)
                            {
                                Foreground = primaryBrush
                            });
                            TxtDefenseContent.Document.Blocks.Add(relParagraph);
                        }
                    }
                }
            }

            // Notify generation success & elapsed server processing time
            double? totalMs = parsedResponse?.TelemetryAndReceipt?.LatencyMs?.TotalMs;
            string durationDetail = totalMs.HasValue && totalMs.Value > 0
                ? string.Format(
                    LocalizedResourceHelper.GetString("Notif_Def_DraftGenerated_Msg2"),
                    totalMs.Value / 1000.0,
                    totalMs.Value)
                : null!;

            var successWin = new NotificationWindow(
                title: LocalizedResourceHelper.GetString("Notif_Def_DraftGenerated_Title"),
                message1: LocalizedResourceHelper.GetString("Notif_Def_DraftGenerated_Msg1"),
                type: NotificationType.Informative,
                message2: durationDetail,
                actionButtonText: LocalizedResourceHelper.GetString("Notif_Btn_Close")
            );
            successWin.Owner = this;
            successWin.ShowDialog();
        }

        private static Paragraph CreateItalicSubheader(string title, Brush foreground, double topMargin = 2)
        {
            var p = new Paragraph
            {
                Margin = new Thickness(0, topMargin, 0, 3)
            };
            p.Inlines.Add(new Italic(new Run(title))
            {
                FontSize = 13,
                Foreground = foreground
            });
            return p;
        }

        private static string FormatTagName(string tagName)
        {
            bool isSpanish = LanguageManager.CurrentLanguage?.Code
                .Equals("es", StringComparison.OrdinalIgnoreCase) == true;

            return tagName switch
            {
                "STATISTICAL_ANALYSIS" => isSpanish ? "ANÁLISIS ESTADÍSTICO" : "STATISTICAL ANALYSIS",
                "OPERATIONAL_MEASUREMENT_CONTEXT" => isSpanish ? "CONTEXTO DE MEDICIÓN OPERATIVA" : "OPERATIONAL MEASUREMENT CONTEXT",
                "CORRECTIVE_ACTIONS" => isSpanish ? "ACCIONES" : "CORRECTIVE ACTIONS",
                "SOFTWARE_STATUS" => isSpanish ? "ESTADO DEL SOFTWARE" : "SOFTWARE STATUS",
                _ => tagName.Replace('_', ' ')
            };
        }

        private void DefenseWindow_Loaded(object sender, RoutedEventArgs e)
        {
            Loaded -= DefenseWindow_Loaded;
            //ShowAuditPayloadPreview();
        }

        private void OpenCorrectiveActionSelectionModal()
        {
            var selectionWin = new CorrectiveActionSelectionWindow(
                ViewModel.AvailableCapas,
                ViewModel.SelectedCorrectiveAction)
            {
                Owner = this
            };

            if (selectionWin.ShowDialog() == true && selectionWin.SelectedCorrectiveAction != null)
            {
                ViewModel.ApplySelectedCorrectiveAction(selectionWin.SelectedCorrectiveAction);
            }
        }

        private void ShowAuditPayloadPreview()
        {
            string jsonPreview = ViewModel.GetSerializedPayload();
            var previewWin = new NotificationWindow(
                title: LocalizedResourceHelper.GetString("Notif_Def_PayloadPreview_Title"),
                message1: jsonPreview,
                type: NotificationType.Informative,
                actionButtonText: LocalizedResourceHelper.GetString("Notif_Btn_Close")
            );
            previewWin.Owner = this;
            previewWin.ShowDialog();
        }

        private void BtnAuditorMode_Click(object sender, RoutedEventArgs e)
        {
            var auditorWindow = new AuditorModeView();
            auditorWindow.Closed += (_, _) => LoadSavedPdfsOnStartup();
            auditorWindow.Show();
        }

        private void LoadSavedPdfsOnStartup()
        {
            NormsSelectionContainer.Children.Clear();
            ViewModel.ClearNormSelections();

            string appStorageFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "RQSapp",
                "AuditorModePDFs"
            );

            if (!Directory.Exists(appStorageFolder)) return;

            string[] vaultFiles = Directory.GetFiles(appStorageFolder, "*.isovault")
                .OrderByDescending(File.GetLastWriteTimeUtc)
                .ToArray();

            foreach (string filePath in vaultFiles)
            {
                var item = new RQSapp.Models.SavedNormItem
                {
                    DisplayName = Path.GetFileName(filePath),
                    FilePath = filePath
                };

                AddSelectableNormCard(item);
            }
        }

        private void AddSelectableNormCard(RQSapp.Models.SavedNormItem item)
        {
            string cleanLabel = Path.GetFileNameWithoutExtension(item.DisplayName);

            Border card = new Border
            {
                Width = 85,
                Height = 95,
                Margin = new Thickness(0, 0, 8, 0),
                Background = Brushes.White,
                BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#DDDDDD")),
                BorderThickness = new Thickness(1.5),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(4),
                Cursor = Cursors.Hand,
                Tag = item
            };

            Grid cardGrid = new Grid();

            Grid contentGrid = new Grid();
            contentGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            contentGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            TextBlock icon = new TextBlock
            {
                Text = "🛡️",
                FontSize = 26,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#1B7F46"))
            };
            Grid.SetRow(icon, 0);

            TextBlock label = new TextBlock
            {
                Text = cleanLabel,
                FontSize = 10,
                Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#333333")),
                TextTrimming = TextTrimming.CharacterEllipsis,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(2, 2, 2, 0),
                ToolTip = $"Verified ISO Vault: {item.DisplayName}"
            };
            Grid.SetRow(label, 1);

            contentGrid.Children.Add(icon);
            contentGrid.Children.Add(label);

            CheckBox chkSelect = new CheckBox
            {
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(2, 2, 0, 0),
                Cursor = Cursors.Hand,
                ToolTip = "Select ISO Vault for defense"
            };

            Button btnDelete = new Button
            {
                Content = "✕",
                FontSize = 9,
                FontWeight = FontWeights.Bold,
                Width = 16,
                Height = 16,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 0, 2, 0),
                Background = Brushes.Transparent,
                Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#888888")),
                Style = null,
                Padding = new Thickness(0),
                Cursor = Cursors.Hand,
                ToolTip = "Delete ISO Vault"
            };

            btnDelete.MouseEnter += (s, e) => btnDelete.Foreground = Brushes.Red;
            btnDelete.MouseLeave += (s, e) => btnDelete.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#888888"));

            btnDelete.Click += (s, e) =>
            {
                e.Handled = true;
                RemoveNormCard(card, item);
            };

            void ToggleCardSelection(bool isChecked)
            {
                chkSelect.IsChecked = isChecked;
                ViewModel.SetNormSelection(item.FilePath, isChecked);

                if (isChecked)
                {
                    card.BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#1B7F46"));
                    card.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#EEF9F2"));
                }
                else
                {
                    card.BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#DDDDDD"));
                    card.Background = Brushes.White;
                }
            }

            chkSelect.Checked += (s, e) => ToggleCardSelection(true);
            chkSelect.Unchecked += (s, e) => ToggleCardSelection(false);

            card.MouseDown += (s, e) =>
            {
                if (e.LeftButton == MouseButtonState.Pressed)
                {
                    ToggleCardSelection(!(chkSelect.IsChecked ?? false));
                }
            };

            cardGrid.Children.Add(contentGrid);
            cardGrid.Children.Add(chkSelect);
            cardGrid.Children.Add(btnDelete);
            card.Child = cardGrid;

            NormsSelectionContainer.Children.Add(card);
        }

        private void RemoveNormCard(Border card, RQSapp.Models.SavedNormItem item)
        {
            var confirmWin = new NotificationWindow(
                title: LocalizedResourceHelper.GetString("Notif_Def_RemoveNorm_Title"),
                message1: string.Format(
                    LocalizedResourceHelper.GetString("Notif_Def_RemoveNorm_Msg1"),
                    Path.GetFileName(item.FilePath)),
                type: NotificationType.Warning,
                showCancelButton: true
            );
            confirmWin.Owner = this;

            if (confirmWin.ShowDialog() == true)
            {
                NormsSelectionContainer.Children.Remove(card);
                ViewModel.SetNormSelection(item.FilePath, false);

                try
                {
                    if (File.Exists(item.FilePath)) File.Delete(item.FilePath);
                }
                catch { /* Handle locked files gracefully */ }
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
                ViewModel.AttachSignature(openFileDialog.FileName);
                TxtSignaturePath.Text = ViewModel.SignatureFileName;
                TxtSignaturePath.Foreground = Brushes.Black;
            }
        }

        private void BtnInclude_Click(object sender, RoutedEventArgs e)
        {
            ViewModel.GeneratedDefenseText = new TextRange(
                TxtDefenseContent.Document.ContentStart,
                TxtDefenseContent.Document.ContentEnd
            ).Text.Trim();

            ViewModel.IncludeDefenseCommand.Execute(null);
        }
    }
}