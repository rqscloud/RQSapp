using CommunityToolkit.Mvvm.DependencyInjection;
using RQSapp.Core.Cloud;
using RQSapp.Helpers;
using RQSapp.Models;
using RQSapp.Resources.Languages;
using RQSapp.Views;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace RQSapp.ViewModels
{
    public class AuditorModeViewModel : INotifyPropertyChanged
    {
        private const int TargetInspectionCount = 10;

        private static readonly HashSet<string> AllowedSignatureExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".png",
            ".jpg",
            ".jpeg",
            ".bmp",
            ".gif",
            ".tif",
            ".tiff",
            ".webp"
        };

        private readonly ICloudApiManager _cloudApiManager;
        private readonly List<ReviewPoint> _reviewPoints = new();
        private readonly Dictionary<object, string> _originalExtractedTexts = new();

        private int _currentReviewIndex = -1;
        private string _currentPdfPath;
        private IsoDocument _loadedDocument;
        private string _selectedSignatureFilePath;
        private ActionPhase _currentPhase = ActionPhase.Extract;
        private bool _isOperationInProgress;
        private bool _isTaggingCompleted;
        private bool _isCurrentSessionSaved;

        private string _lastParseExecutionId;
        private string _stagedVaultPath;
        private VaultBuildResult _stagedVaultResult;
        private int _lastEditsAppliedCount;

        // Events to notify the View when imperative UI actions are required
        public event Action<string> PdfLoadRequested;
        public event Action<IsoDocument> DocumentExtracted;
        public event Action<ReviewPoint> ReviewPointChanged;
        public event Action SyncFromViewRequested;
        public event Action FocusApproverRequested;

        public enum StageAnimationType { Extraction, Embedding, Drafter }
        public event Action<StageAnimationType> StageAnimationStarted;
        public event Func<Task> StageAnimationStopRequested;

        public ObservableCollection<SavedNormItem> SavedNorms { get; } = new();
        public IEnumerable<LanguageInfo> SupportedLanguages => LanguageManager.SupportedLanguages;
        public IReadOnlyList<string> NormLanguages { get; } = new[] { "es", "en" };

        private LanguageInfo _selectedLanguage;
        public LanguageInfo SelectedLanguage
        {
            get => _selectedLanguage;
            set
            {
                if (SetProperty(ref _selectedLanguage, value) && value != null && !string.IsNullOrWhiteSpace(value.Code))
                {
                    NormLanguage = value.Code.Trim().ToLowerInvariant();
                }
            }
        }

        private string _normLanguage = "es";
        public string NormLanguage
        {
            get => _normLanguage;
            set => SetProperty(ref _normLanguage, value);
        }

        private string _isoCode = string.Empty;
        public string IsoCode
        {
            get => _isoCode;
            set => SetProperty(ref _isoCode, value);
        }

        private string _editionYearText = string.Empty;
        public string EditionYearText
        {
            get => _editionYearText;
            set => SetProperty(ref _editionYearText, value);
        }

        private string _extractButtonText = "Extract";
        public string ExtractButtonText
        {
            get => _extractButtonText;
            set => SetProperty(ref _extractButtonText, value);
        }

        private bool _isExtractEnabled = true;
        public bool IsExtractEnabled
        {
            get => _isExtractEnabled;
            set => SetProperty(ref _isExtractEnabled, value);
        }

        private bool _isSaveEnabled;
        public bool IsSaveEnabled
        {
            get => _isSaveEnabled;
            set => SetProperty(ref _isSaveEnabled, value);
        }

        private bool _isDocumentLoaded;
        public bool IsDocumentLoaded
        {
            get => _isDocumentLoaded;
            set => SetProperty(ref _isDocumentLoaded, value);
        }

        private string _approverName;
        public string ApproverName
        {
            get => _approverName;
            set
            {
                if (SetProperty(ref _approverName, value))
                {
                    UpdateSaveButtonState();
                }
            }
        }

        private string _signatureDisplayName;
        public string SignatureDisplayName
        {
            get => _signatureDisplayName;
            set => SetProperty(ref _signatureDisplayName, value);
        }

        private string _reviewBadgeText;
        public string ReviewBadgeText
        {
            get => _reviewBadgeText;
            set => SetProperty(ref _reviewBadgeText, value);
        }

        private string _reviewStatusText;
        public string ReviewStatusText
        {
            get => _reviewStatusText;
            set => SetProperty(ref _reviewStatusText, value);
        }

        private string _leftHeaderText;
        public string LeftHeaderText
        {
            get => _leftHeaderText;
            set => SetProperty(ref _leftHeaderText, value);
        }

        private string _rightHeaderText;
        public string RightHeaderText
        {
            get => _rightHeaderText;
            set => SetProperty(ref _rightHeaderText, value);
        }

        private bool _canGoPrevious;
        public bool CanGoPrevious
        {
            get => _canGoPrevious;
            set => SetProperty(ref _canGoPrevious, value);
        }

        private bool _canGoNext;
        public bool CanGoNext
        {
            get => _canGoNext;
            set => SetProperty(ref _canGoNext, value);
        }

        public IsoDocument LoadedDocument => _loadedDocument;
        public string CurrentPdfPath => _currentPdfPath;

        public ICommand ExtractOrTagCommand { get; }
        public ICommand SaveCommand { get; }
        public ICommand NextCommand { get; }
        public ICommand PreviousCommand { get; }

        public AuditorModeViewModel()
            : this(Ioc.Default.GetRequiredService<ICloudApiManager>())
        {
        }

        public AuditorModeViewModel(ICloudApiManager cloudApiManager)
        {
            _cloudApiManager = cloudApiManager ?? throw new ArgumentNullException(nameof(cloudApiManager));
            _cloudApiManager.TelemetryUpdated += OnCloudTelemetryUpdated;
            if (_cloudApiManager.LatestTelemetry is not null)
            {
                ApplyNormTelemetry(_cloudApiManager.LatestTelemetry);
            }
            SelectedLanguage = LanguageManager.CurrentLanguage ?? LanguageManager.SupportedLanguages.FirstOrDefault();

            ExtractOrTagCommand = new RelayCommand(async () => await ExecuteExtractOrTagAsync());
            SaveCommand = new RelayCommand(async () => await SaveAsync());
            NextCommand = new RelayCommand(NextReviewPoint);
            PreviousCommand = new RelayCommand(PreviousReviewPoint);
            SelectedLanguage = LanguageManager.CurrentLanguage ?? LanguageManager.SupportedLanguages.First();
            NormLanguage = SelectedLanguage.Code.Trim().ToLowerInvariant();

            LoadSavedPdfsOnStartup();
        }

        private static Window? GetActiveOwnerWindow()
        {
            return Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive)
                   ?? Application.Current?.MainWindow;
        }

        private static void ShowDestructiveNotification(string title, string message)
        {
            var win = new NotificationWindow(
                title,
                message,
                NotificationType.Destructive,
                actionButtonText: LocalizedResourceHelper.GetString("Notif_Btn_Close")
            );
            win.Owner = GetActiveOwnerWindow();
            win.ShowDialog();
        }

        private static void ShowWarningNotification(string title, string message)
        {
            var win = new NotificationWindow(
                title,
                message,
                NotificationType.Warning,
                actionButtonText: LocalizedResourceHelper.GetString("Notif_Btn_Close")
            );
            win.Owner = GetActiveOwnerWindow();
            win.ShowDialog();
        }

        private static void ShowInfoNotification(string title, string message)
        {
            var win = new NotificationWindow(
                title,
                message,
                NotificationType.Informative,
                actionButtonText: LocalizedResourceHelper.GetString("Notif_Btn_Close")
            );
            win.Owner = GetActiveOwnerWindow();
            win.ShowDialog();
        }

        private static bool ShowWarningConfirmation(string title, string message)
        {
            var win = new NotificationWindow(
                title,
                message,
                NotificationType.Warning,
                showCancelButton: true
            );
            win.Owner = GetActiveOwnerWindow();
            return win.ShowDialog() == true;
        }

        private string GetAppStorageFolder()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "RQSapp",
                "AuditorModePDFs"
            );
        }

        public void LoadSavedPdfsOnStartup()
        {
            try
            {
                SavedNorms.Clear();
                string appStorageFolder = GetAppStorageFolder();

                if (!Directory.Exists(appStorageFolder)) return;

                string[] savedFiles = Directory.GetFiles(appStorageFolder, "*.*")
                    .Where(f => f.EndsWith(".isovault", StringComparison.OrdinalIgnoreCase) ||
                                f.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) ||
                                f.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                    .OrderByDescending(File.GetLastWriteTimeUtc)
                    .ToArray();

                foreach (string filePath in savedFiles)
                {
                    string fileName = Path.GetFileName(filePath);
                    SavedNorms.Add(new SavedNormItem
                    {
                        DisplayName = fileName,
                        FilePath = filePath
                    });
                }
            }
            catch (Exception ex)
            {
                ShowDestructiveNotification(
                    LocalizedResourceHelper.GetString("Notif_Aud_Ex_LoadSavedPdfs_Title"),
                    ex.Message
                );
            }
        }

        public void DeleteSavedNorm(SavedNormItem item)
        {
            if (item == null) return;

            SavedNorms.Remove(item);

            try
            {
                if (File.Exists(item.FilePath))
                {
                    File.Delete(item.FilePath);
                }
            }
            catch (Exception ex)
            {
                ShowDestructiveNotification(
                    LocalizedResourceHelper.GetString("Notif_Aud_Ex_DeleteSavedNorm_Title"),
                    ex.Message
                );
            }
        }

        public void LoadPdf(string originalFilePath)
        {
            try
            {
                // 1. Invalid / Non-PDF File Guard
                if (string.IsNullOrWhiteSpace(originalFilePath))
                {
                    ShowWarningNotification(
                        LocalizedResourceHelper.GetString("Notif_Aud_InvalidPdf_Title"),
                        LocalizedResourceHelper.GetString("Notif_Aud_InvalidPdf_Msg1")
                    );
                    return;
                }

                string extension = Path.GetExtension(originalFilePath);
                if (!string.Equals(extension, ".pdf", StringComparison.OrdinalIgnoreCase))
                {
                    ShowWarningNotification(
                        LocalizedResourceHelper.GetString("Notif_Aud_UnsupportedFormat_Title"),
                        LocalizedResourceHelper.GetString("Notif_Aud_UnsupportedFormat_Msg1")
                    );
                    return;
                }

                if (!File.Exists(originalFilePath))
                {
                    ShowWarningNotification(
                        LocalizedResourceHelper.GetString("Notif_Aud_PdfNotFound_Title"),
                        LocalizedResourceHelper.GetString("Notif_Aud_PdfNotFound_Msg1")
                    );
                    return;
                }

                try
                {
                    using var stream = File.OpenRead(originalFilePath);
                    if (stream.Length == 0)
                    {
                        ShowWarningNotification(
                            LocalizedResourceHelper.GetString("Notif_Aud_EmptyPdf_Title"),
                            LocalizedResourceHelper.GetString("Notif_Aud_EmptyPdf_Msg1")
                        );
                        return;
                    }
                }
                catch (Exception ex)
                {
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_Aud_Ex_LoadPdf_Title"),
                        ex.Message
                    );
                    return;
                }

                // 2. Discard Unsaved Session Warning
                bool hasUnsavedProgress = !_isCurrentSessionSaved &&
                                          (_loadedDocument != null || _isTaggingCompleted || _stagedVaultResult != null);
                if (hasUnsavedProgress)
                {
                    bool confirmedDiscard = ShowWarningConfirmation(
                        LocalizedResourceHelper.GetString("Notif_Aud_DiscardSession_Title"),
                        LocalizedResourceHelper.GetString("Notif_Aud_DiscardSession_Msg1")
                    );
                    if (!confirmedDiscard)
                    {
                        return;
                    }
                }

                _currentPdfPath = originalFilePath;
                _loadedDocument = null;
                _reviewPoints.Clear();
                _originalExtractedTexts.Clear();
                _currentReviewIndex = -1;
                _currentPhase = ActionPhase.Extract;
                _isTaggingCompleted = false;
                _isCurrentSessionSaved = false;
                _lastParseExecutionId = null;
                _stagedVaultResult = null;
                CleanupStagedVault();

                InferNormMetadataFromFileName(originalFilePath);

                ExtractButtonText = "Extract";
                IsDocumentLoaded = true;
                ReviewBadgeText = "Point 0/0";
                ReviewStatusText = "Verify ISO Code, Year, and Language, then click 'Extract'.";
                CanGoPrevious = false;
                CanGoNext = false;

                UpdateExtractOrTagButtonState();
                UpdateSaveButtonState();

                PdfLoadRequested?.Invoke(originalFilePath);
            }
            catch (Exception ex)
            {
                ShowDestructiveNotification(
                    LocalizedResourceHelper.GetString("Notif_Aud_Ex_LoadPdf_Title"),
                    ex.Message
                );
            }
        }

        private void InferNormMetadataFromFileName(string pdfPath)
        {
            NormLanguage = (LanguageManager.CurrentLanguage?.Code ?? "es").Trim().ToLowerInvariant();

            string stem = Path.GetFileNameWithoutExtension(pdfPath) ?? string.Empty;

            // Detect 4-digit edition year (e.g., 2015, 2016)
            var yearMatch = Regex.Match(stem, @"(?<!\d)(?<year>(?:19|20)\d{2})(?!\d)");
            if (yearMatch.Success)
            {
                EditionYearText = yearMatch.Groups["year"].Value;
                stem = stem.Remove(yearMatch.Index, yearMatch.Length);
            }

            string cleanedCode = Regex.Replace(stem, @"[_\-]+", " ").Trim();
            cleanedCode = Regex.Replace(cleanedCode, @"\s{2,}", " ");
            if (!string.IsNullOrWhiteSpace(cleanedCode))
            {
                IsoCode = cleanedCode;
            }
        }

        public void SetSignatureFile(string filePath)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(filePath))
                {
                    _selectedSignatureFilePath = null;
                    SignatureDisplayName = string.Empty;
                    UpdateSaveButtonState();
                    return;
                }

                string extension = Path.GetExtension(filePath);
                if (string.IsNullOrWhiteSpace(extension) || !AllowedSignatureExtensions.Contains(extension))
                {
                    ShowWarningNotification(
                        LocalizedResourceHelper.GetString("Notif_Aud_UnsupportedSigFormat_Title"),
                        LocalizedResourceHelper.GetString("Notif_Aud_UnsupportedSigFormat_Msg1")
                    );
                    return;
                }

                if (!File.Exists(filePath))
                {
                    ShowWarningNotification(
                        LocalizedResourceHelper.GetString("Notif_Aud_SigNotFound_Title"),
                        LocalizedResourceHelper.GetString("Notif_Aud_SigNotFound_Msg1")
                    );
                    return;
                }

                using (var stream = File.OpenRead(filePath))
                {
                    if (stream.Length == 0)
                    {
                        ShowWarningNotification(
                            LocalizedResourceHelper.GetString("Notif_Aud_EmptySigFile_Title"),
                            LocalizedResourceHelper.GetString("Notif_Aud_EmptySigFile_Msg1")
                        );
                        return;
                    }
                }

                _selectedSignatureFilePath = filePath;
                SignatureDisplayName = Path.GetFileName(filePath);
                UpdateSaveButtonState();
            }
            catch (Exception ex)
            {
                ShowDestructiveNotification(
                    LocalizedResourceHelper.GetString("Notif_Aud_Ex_SetSignature_Title"),
                    ex.Message
                );
            }
        }

        public void NextReviewPoint()
        {
            if (_currentReviewIndex < _reviewPoints.Count - 1)
            {
                GoToReviewPoint(_currentReviewIndex + 1);
            }
        }

        public void PreviousReviewPoint()
        {
            if (_currentReviewIndex > 0)
            {
                GoToReviewPoint(_currentReviewIndex - 1);
            }
        }

        public void SelectReviewPointBySectionId(string sectionId)
        {
            int index = _reviewPoints.FindIndex(r => r.SectionId == sectionId && !r.IsVisited);
            if (index < 0)
            {
                index = _reviewPoints.FindIndex(r => r.SectionId == sectionId);
            }

            if (index >= 0)
            {
                GoToReviewPoint(index);
            }
        }

        private void GoToReviewPoint(int index)
        {
            if (_reviewPoints == null || _reviewPoints.Count == 0) return;
            if (index < 0 || index >= _reviewPoints.Count) return;

            _currentReviewIndex = index;
            ReviewPoint currentPoint = _reviewPoints[_currentReviewIndex];
            currentPoint.IsVisited = true;

            int visitedCount = _reviewPoints.Count(p => p.IsVisited);
            bool allReviewed = visitedCount >= _reviewPoints.Count;

            ReviewBadgeText = $"Point {index + 1}/{_reviewPoints.Count} ({visitedCount}/{_reviewPoints.Count} checked)";
            ReviewStatusText = allReviewed
                ? $"{currentPoint.Description} — All points reviewed. Click 'Tag' to build .isovault."
                : currentPoint.Description;

            LeftHeaderText = currentPoint.CheckType switch
            {
                ReviewPointType.HierarchyNesting => $"Nesting Path: {currentPoint.HierarchyBreadcrumb}",
                ReviewPointType.BoundaryAttachment => $"Boundary Check — Clause {currentPoint.SectionId}",
                _ => $"Extracted Clause {currentPoint.SectionId}"
            };

            RightHeaderText = $"PDF Page {currentPoint.PageNumber} (Clause {currentPoint.SectionId})";

            CanGoPrevious = _currentReviewIndex > 0;
            CanGoNext = _currentReviewIndex < _reviewPoints.Count - 1;

            UpdateExtractOrTagButtonState();
            ReviewPointChanged?.Invoke(currentPoint);
        }

        private void UpdateExtractOrTagButtonState()
        {
            if (_isOperationInProgress)
            {
                IsExtractEnabled = false;
                return;
            }

            if (_currentPhase == ActionPhase.Extract)
            {
                IsExtractEnabled = IsDocumentLoaded;
            }
            else if (_currentPhase == ActionPhase.Tag)
            {
                IsExtractEnabled = _reviewPoints.Count == 0 || _reviewPoints.All(p => p.IsVisited);
            }
        }

        private void UpdateSaveButtonState()
        {
            bool hasApprover = !string.IsNullOrWhiteSpace(ApproverName);
            bool hasSignature = !string.IsNullOrEmpty(_selectedSignatureFilePath) && File.Exists(_selectedSignatureFilePath);

            IsSaveEnabled = !_isOperationInProgress && _isTaggingCompleted && _stagedVaultResult != null && hasApprover && hasSignature;
        }

        public async Task ExecuteExtractOrTagAsync(CancellationToken ct = default)
        {
            if (_currentPhase == ActionPhase.Extract)
            {
                await ExecuteCloudExtractionAsync(ct);
            }
            else if (_currentPhase == ActionPhase.Tag)
            {
                await ExecuteCloudVaultBuildAsync(ct);
            }
        }

        private async Task ExecuteCloudExtractionAsync(CancellationToken ct)
        {
            if (string.IsNullOrEmpty(_currentPdfPath) || !File.Exists(_currentPdfPath))
            {
                ShowWarningNotification(
                    LocalizedResourceHelper.GetString("Notif_Aud_Warning_Title"),
                    LocalizedResourceHelper.GetString("Notif_Aud_LoadPdfFirst_Msg1")
                );
                return;
            }

            if (string.IsNullOrWhiteSpace(IsoCode))
            {
                ShowWarningNotification(
                    LocalizedResourceHelper.GetString("Notif_Aud_ValidationWarning_Title"),
                    LocalizedResourceHelper.GetString("Notif_Aud_EnterIsoCode_Msg1")
                );
                return;
            }

            if (!int.TryParse(EditionYearText?.Trim(), out int editionYear) || editionYear < 1900 || editionYear > 2100)
            {
                ShowWarningNotification(
                    LocalizedResourceHelper.GetString("Notif_Aud_ValidationWarning_Title"),
                    LocalizedResourceHelper.GetString("Notif_Aud_EnterEditionYear_Msg1")
                );
                return;
            }

            string selectedLang = string.IsNullOrWhiteSpace(NormLanguage) ? string.Empty : NormLanguage.Trim().ToLowerInvariant();
            if (!NormLanguages.Contains(selectedLang, StringComparer.OrdinalIgnoreCase))
            {
                ShowWarningNotification(
                    LocalizedResourceHelper.GetString("Notif_Aud_InvalidNormLang_Title"),
                    string.Format(
                        LocalizedResourceHelper.GetString("Notif_Aud_InvalidNormLang_Msg1"),
                        string.Join(", ", NormLanguages)
                    )
                );
                return;
            }

            var telemetry = _cloudApiManager.LatestTelemetry;
            if (telemetry is not null)
            {
                int standardRemaining = Math.Max(0, telemetry.NormsLimit - telemetry.NormsUsed);
                int graceRemaining = Math.Max(0, telemetry.NormsGraceRemaining);
                if (standardRemaining == 0 && graceRemaining == 0)
                {
                    ShowWarningNotification(
                        LocalizedResourceHelper.GetString("Notif_Aud_QuotaExhausted_Title"),
                        LocalizedResourceHelper.GetString("Notif_Aud_QuotaExhausted_Msg1")
                    );
                    return;
                }
            }

            try
            {
                _isOperationInProgress = true;
                _isTaggingCompleted = false;
                _isCurrentSessionSaved = false;
                UpdateExtractOrTagButtonState();
                UpdateSaveButtonState();
                ExtractButtonText = "Extracting...";
                ReviewStatusText = "Uploading document...";

                StageAnimationStarted?.Invoke(StageAnimationType.Extraction);

                string pdfSha256 = await ComputeFileSha256Async(_currentPdfPath, ct);

                var request = new NormParseRequest
                {
                    PdfFilePath = _currentPdfPath,
                    IsoCode = IsoCode.Trim(),
                    EditionYear = editionYear.ToString(),
                    Language = selectedLang,
                    SourcePdfSha256 = pdfSha256
                };

                var progress = new Progress<string>(status => ReviewStatusText = status);
                CloudApiResult<NormParseResult> result = await _cloudApiManager.ExtractNormClausesAsync(request, progress, ct);

                if (!result.IsSuccess || result.Data == null)
                {
                    ExtractButtonText = "Extract";
                    ReviewStatusText = "Extraction failed.";
                    if (StageAnimationStopRequested != null)
                    {
                        await StageAnimationStopRequested.Invoke();
                    }
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_Aud_CloudExtractError_Title"),
                        result.UserMessage
                    );
                    return;
                }

                _lastParseExecutionId = result.Data.ExecutionId;
                _loadedDocument = DeserializeIsoDocument(
                    result.Data.Clauses,
                    Path.GetFileNameWithoutExtension(_currentPdfPath));

                if (_loadedDocument == null || _loadedDocument.Sections == null || _loadedDocument.Sections.Count == 0)
                {
                    ExtractButtonText = "Extract";
                    if (StageAnimationStopRequested != null)
                    {
                        await StageAnimationStopRequested.Invoke();
                    }
                    ShowWarningNotification(
                        LocalizedResourceHelper.GetString("Notif_Aud_ExtractWarning_Title"),
                        LocalizedResourceHelper.GetString("Notif_Aud_NoClausesReturned_Msg1")
                    );
                    return;
                }

                if (StageAnimationStopRequested != null)
                {
                    await StageAnimationStopRequested.Invoke();
                }

                SnapshotOriginalTexts(_loadedDocument);
                DocumentExtracted?.Invoke(_loadedDocument);
                GenerateReviewPointsFromDocument(_loadedDocument);

                _currentPhase = ActionPhase.Tag;
                ExtractButtonText = "Tag";

                if (_reviewPoints.Count > 0)
                {
                    GoToReviewPoint(0);
                }

                ShowInfoNotification(
                    LocalizedResourceHelper.GetString("Notif_Aud_ExtractComplete_Title"),
                    string.Format(
                        LocalizedResourceHelper.GetString("Notif_Aud_ExtractComplete_Msg1"),
                        IsoCode.Trim(),
                        editionYear,
                        result.Data.DurationMs,
                        _reviewPoints.Count
                    )
                );
            }
            catch (Exception ex)
            {
                ExtractButtonText = "Extract";
                if (StageAnimationStopRequested != null)
                {
                    await StageAnimationStopRequested.Invoke();
                }
                ShowDestructiveNotification(
                    LocalizedResourceHelper.GetString("Notif_Aud_Ex_CloudExtraction_Title"),
                    ex.Message
                );
            }
            finally
            {
                if (StageAnimationStopRequested != null)
                {
                    await StageAnimationStopRequested.Invoke();
                }

                _isOperationInProgress = false;
                UpdateExtractOrTagButtonState();
                UpdateSaveButtonState();
            }
        }

        private async Task ExecuteCloudVaultBuildAsync(CancellationToken ct)
        {
            if (_loadedDocument == null)
            {
                ShowWarningNotification(
                    LocalizedResourceHelper.GetString("Notif_Aud_Warning_Title"),
                    LocalizedResourceHelper.GetString("Notif_Aud_NoExtractedDoc_Msg1")
                );
                return;
            }

            if (_reviewPoints.Any(p => !p.IsVisited))
            {
                ShowWarningNotification(
                    LocalizedResourceHelper.GetString("Notif_Aud_InspectionIncomplete_Title"),
                    LocalizedResourceHelper.GetString("Notif_Aud_InspectionIncomplete_Msg1")
                );
                return;
            }

            try
            {
                _isOperationInProgress = true;
                UpdateExtractOrTagButtonState();
                UpdateSaveButtonState();
                ExtractButtonText = "Embedding...";

                StageAnimationStarted?.Invoke(StageAnimationType.Embedding);

                // Sync all manual edits made in the RichTextBox back into _loadedDocument
                SyncFromViewRequested?.Invoke();
                _lastEditsAppliedCount = CountAppliedEdits(_loadedDocument);

                CleanupStagedVault();
                string safeBaseName = BuildSanitizedVaultBaseName();
                _stagedVaultPath = Path.Combine(Path.GetTempPath(), $"{safeBaseName}_{Guid.NewGuid():N}.isovault");

                var vaultRequest = new VaultBuildInput
                {
                    CorrectedClauses = _loadedDocument,
                    OutputVaultPath = _stagedVaultPath,
                    EmbeddingDimensions = 1024,
                    VectorPrecision = "float16",
                    BatchSize = 500,
                    ForceRecompute = _lastEditsAppliedCount > 0,
                    ReviewedBy = string.IsNullOrWhiteSpace(ApproverName) ? Environment.UserName : ApproverName.Trim(),
                    EditsAppliedCount = _lastEditsAppliedCount,
                    ParentExecutionId = _lastParseExecutionId
                };

                var progress = new Progress<string>(status => ReviewStatusText = status);
                CloudApiResult<VaultBuildResult> vaultResult = await _cloudApiManager.BuildAndSaveVaultAsync(vaultRequest, progress, ct);

                if (!vaultResult.IsSuccess || vaultResult.Data == null)
                {
                    ReviewStatusText = "Embedding failed.";
                    if (StageAnimationStopRequested != null)
                    {
                        await StageAnimationStopRequested.Invoke();
                    }
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_Aud_CloudEmbedError_Title"),
                        vaultResult.UserMessage
                    );
                    return;
                }

                if (StageAnimationStopRequested != null)
                {
                    await StageAnimationStopRequested.Invoke();
                }

                _stagedVaultResult = vaultResult.Data;
                _isTaggingCompleted = true;
                _isCurrentSessionSaved = false;

                string shortSha = _stagedVaultResult.Sha256.Length >= 12
                    ? _stagedVaultResult.Sha256[..12]
                    : _stagedVaultResult.Sha256;

                ReviewStatusText = $"Vault ready ({_stagedVaultResult.ClausesCount} clauses | SHA256: {shortSha}...). Enter Approver Name & Signature to Save.";

                ShowInfoNotification(
                    LocalizedResourceHelper.GetString("Notif_Aud_VaultBuilt_Title"),
                    string.Format(
                        LocalizedResourceHelper.GetString("Notif_Aud_VaultBuilt_Msg1"),
                        _stagedVaultResult.ClausesCount,
                        _stagedVaultResult.FileSizeBytes / 1024.0,
                        shortSha
                    )
                );
            }
            catch (Exception ex)
            {
                if (StageAnimationStopRequested != null)
                {
                    await StageAnimationStopRequested.Invoke();
                }
                ShowDestructiveNotification(
                    LocalizedResourceHelper.GetString("Notif_Aud_Ex_CloudVaultBuild_Title"),
                    ex.Message
                );
            }
            finally
            {
                if (StageAnimationStopRequested != null)
                {
                    await StageAnimationStopRequested.Invoke();
                }

                _isOperationInProgress = false;
                ExtractButtonText = "Tag";
                UpdateExtractOrTagButtonState();
                UpdateSaveButtonState();
            }
        }

        private static IsoDocument DeserializeIsoDocument(JsonElement clausesElement, string fallbackDocName)
        {
            var options = new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
                NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString
            };

            if (clausesElement.ValueKind == JsonValueKind.Object)
            {
                var doc = JsonSerializer.Deserialize<IsoDocument>(clausesElement.GetRawText(), options);
                if (doc != null && string.IsNullOrWhiteSpace(doc.DocumentName))
                {
                    doc.DocumentName = fallbackDocName;
                }
                return doc;
            }

            if (clausesElement.ValueKind == JsonValueKind.Array)
            {
                var sections = JsonSerializer.Deserialize<List<IsoSection>>(clausesElement.GetRawText(), options) ?? new();
                return new IsoDocument
                {
                    DocumentName = fallbackDocName,
                    Sections = sections
                };
            }

            return null;
        }

        private void SnapshotOriginalTexts(IsoDocument doc)
        {
            _originalExtractedTexts.Clear();
            if (doc?.Sections == null) return;

            void Capture(List<IsoSection> sections)
            {
                foreach (var sec in sections)
                {
                    _originalExtractedTexts[sec] = sec.Title ?? string.Empty;
                    if (sec.Paragraphs != null)
                    {
                        foreach (var p in sec.Paragraphs)
                        {
                            _originalExtractedTexts[p] = p.Sentence ?? string.Empty;
                        }
                    }
                    if (sec.Subsections != null && sec.Subsections.Count > 0)
                    {
                        Capture(sec.Subsections);
                    }
                }
            }

            Capture(doc.Sections);
        }

        private int CountAppliedEdits(IsoDocument doc)
        {
            if (doc?.Sections == null || _originalExtractedTexts.Count == 0) return 0;

            int edits = 0;
            void Count(List<IsoSection> sections)
            {
                foreach (var sec in sections)
                {
                    if (_originalExtractedTexts.TryGetValue(sec, out string origTitle) &&
                        !string.Equals(origTitle, sec.Title ?? string.Empty, StringComparison.Ordinal))
                    {
                        edits++;
                    }

                    if (sec.Paragraphs != null)
                    {
                        foreach (var p in sec.Paragraphs)
                        {
                            if (_originalExtractedTexts.TryGetValue(p, out string origSentence) &&
                                !string.Equals(origSentence, p.Sentence ?? string.Empty, StringComparison.Ordinal))
                            {
                                edits++;
                            }
                        }
                    }

                    if (sec.Subsections != null && sec.Subsections.Count > 0)
                    {
                        Count(sec.Subsections);
                    }
                }
            }

            Count(doc.Sections);
            return edits;
        }

        private static async Task<string> ComputeFileSha256Async(string filePath, CancellationToken ct)
        {
            await using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
            byte[] hash = await SHA256.HashDataAsync(stream, ct);
            return Convert.ToHexString(hash).ToLowerInvariant();
        }

        private string BuildSanitizedVaultBaseName()
        {
            string raw = $"{IsoCode.Trim()}_{EditionYearText.Trim()}_{NormLanguage.Trim().ToUpperInvariant()}";
            string invalidChars = Regex.Escape(new string(Path.GetInvalidFileNameChars()));
            string sanitized = Regex.Replace(raw, $@"[{invalidChars}\s]+", "_").Trim('_');
            return string.IsNullOrWhiteSpace(sanitized) ? "norm_vault" : sanitized;
        }

        private void CleanupStagedVault()
        {
            if (!string.IsNullOrEmpty(_stagedVaultPath) && File.Exists(_stagedVaultPath))
            {
                try { File.Delete(_stagedVaultPath); } catch { }
            }
            _stagedVaultPath = null;
        }

        private sealed class FlattenedSectionNode
        {
            public IsoSection Section { get; init; }
            public int Depth { get; init; }
            public int OrderIndex { get; init; }
            public List<string> AncestorIds { get; init; }
            public string Breadcrumb { get; init; }
        }

        private void GenerateReviewPointsFromDocument(IsoDocument doc)
        {
            _reviewPoints.Clear();
            if (doc?.Sections == null || doc.Sections.Count == 0) return;

            var nodes = new List<FlattenedSectionNode>();
            int orderCounter = 0;

            void Flatten(List<IsoSection> sections, List<string> currentAncestorIds)
            {
                foreach (var sec in sections)
                {
                    string secId = string.IsNullOrWhiteSpace(sec.Id) ? $"SEC-{orderCounter + 1}" : sec.Id.Trim();
                    var fullPathIds = new List<string>(currentAncestorIds) { secId };

                    nodes.Add(new FlattenedSectionNode
                    {
                        Section = sec,
                        Depth = currentAncestorIds.Count,
                        OrderIndex = orderCounter++,
                        AncestorIds = new List<string>(currentAncestorIds),
                        Breadcrumb = string.Join(" → ", fullPathIds)
                    });

                    if (sec.Subsections != null && sec.Subsections.Count > 0)
                    {
                        Flatten(sec.Subsections, fullPathIds);
                    }
                }
            }

            Flatten(doc.Sections, new List<string>());

            var hierarchyCandidates = new List<ReviewPoint>();
            var boundaryCandidates = new List<ReviewPoint>();
            var contentCandidates = new List<ReviewPoint>();

            foreach (var node in nodes)
            {
                var sec = node.Section;
                var validParagraphs = sec.Paragraphs?
                    .Where(p => !string.IsNullOrWhiteSpace(p.Sentence))
                    .ToList() ?? new List<IsoParagraph>();

                var firstPara = validParagraphs.FirstOrDefault();
                int fallbackPage = firstPara?.Page > 0 ? firstPara.Page : sec.PageSource;

                if (node.Depth >= 1 && !string.IsNullOrWhiteSpace(sec.Id))
                {
                    string parentChain = string.Join(" → ", node.AncestorIds);
                    hierarchyCandidates.Add(new ReviewPoint
                    {
                        SectionId = sec.Id,
                        PageNumber = fallbackPage,
                        CheckType = ReviewPointType.HierarchyNesting,
                        HierarchyBreadcrumb = node.Breadcrumb,
                        AncestorSectionIds = node.AncestorIds,
                        Description = $"[Hierarchy] Confirm clause {sec.Id} ({sec.Title}) is nested under {parentChain}",
                        TargetText = firstPara?.Sentence ?? sec.Title,
                        BBoxes = firstPara?.BBoxes ?? new List<List<double>>(),
                        DocumentOrder = node.OrderIndex * 100
                    });
                }

                if (validParagraphs.Count > 0 && !string.IsNullOrWhiteSpace(sec.Id))
                {
                    bool checkFirst = validParagraphs.Count == 1 || Random.Shared.Next(2) == 0;
                    IsoParagraph boundaryPara = checkFirst ? validParagraphs.First() : validParagraphs.Last();
                    int paraIdx = checkFirst ? 1 : validParagraphs.Count;
                    string edgeLabel = checkFirst ? "First paragraph" : "Last paragraph";
                    string neighborHint = checkFirst ? "previous clause" : "next clause";

                    boundaryCandidates.Add(new ReviewPoint
                    {
                        SectionId = sec.Id,
                        PageNumber = boundaryPara.Page > 0 ? boundaryPara.Page : sec.PageSource,
                        CheckType = ReviewPointType.BoundaryAttachment,
                        HierarchyBreadcrumb = node.Breadcrumb,
                        AncestorSectionIds = node.AncestorIds,
                        TargetParagraph = boundaryPara,
                        Description = $"[Boundary] {edgeLabel} of {sec.Id}: verify it belongs here and did not bleed from {neighborHint}",
                        TargetText = boundaryPara.Sentence,
                        BBoxes = boundaryPara.BBoxes ?? new List<List<double>>(),
                        DocumentOrder = node.OrderIndex * 100 + paraIdx
                    });
                }

                if (validParagraphs.Count > 0)
                {
                    for (int i = 0; i < validParagraphs.Count; i++)
                    {
                        var p = validParagraphs[i];
                        contentCandidates.Add(new ReviewPoint
                        {
                            SectionId = sec.Id,
                            PageNumber = p.Page > 0 ? p.Page : sec.PageSource,
                            CheckType = ReviewPointType.ContentVerification,
                            HierarchyBreadcrumb = node.Breadcrumb,
                            AncestorSectionIds = node.AncestorIds,
                            TargetParagraph = p,
                            Description = $"[Content] Verify extracted text in clause {sec.Id}: {sec.Title}",
                            TargetText = p.Sentence,
                            BBoxes = p.BBoxes ?? new List<List<double>>(),
                            DocumentOrder = node.OrderIndex * 100 + i + 1
                        });
                    }
                }
                else if (!string.IsNullOrWhiteSpace(sec.Id))
                {
                    contentCandidates.Add(new ReviewPoint
                    {
                        SectionId = sec.Id,
                        PageNumber = sec.PageSource,
                        CheckType = ReviewPointType.ContentVerification,
                        HierarchyBreadcrumb = node.Breadcrumb,
                        AncestorSectionIds = node.AncestorIds,
                        Description = $"[Content] Verify clause heading {sec.Id}: {sec.Title}",
                        TargetText = sec.Title,
                        BBoxes = new List<List<double>>(),
                        DocumentOrder = node.OrderIndex * 100
                    });
                }
            }

            var selected = new List<ReviewPoint>();
            var usedKeys = new HashSet<string>();

            string GetPointKey(ReviewPoint rp) =>
                rp.TargetParagraph != null
                    ? $"P:{rp.SectionId}:{rp.TargetParagraph.GetHashCode()}"
                    : $"S:{rp.SectionId}";

            void AddStratifiedSample(List<ReviewPoint> pool, int desiredCount)
            {
                var available = pool.Where(p => !usedKeys.Contains(GetPointKey(p))).ToList();
                if (available.Count == 0 || desiredCount <= 0) return;

                int take = Math.Min(desiredCount, available.Count);
                double stratumSize = (double)available.Count / take;

                for (int s = 0; s < take; s++)
                {
                    int start = (int)Math.Floor(s * stratumSize);
                    int end = (int)Math.Floor((s + 1) * stratumSize);
                    if (end <= start) end = start + 1;
                    if (end > available.Count) end = available.Count;

                    int chosenIdx = Random.Shared.Next(start, end);
                    var chosen = available[chosenIdx];

                    if (usedKeys.Add(GetPointKey(chosen)))
                    {
                        selected.Add(chosen);
                    }
                }
            }

            AddStratifiedSample(hierarchyCandidates, 3);
            AddStratifiedSample(boundaryCandidates, 3);
            AddStratifiedSample(contentCandidates, TargetInspectionCount - selected.Count);

            if (selected.Count < TargetInspectionCount)
            {
                var fallbackPool = hierarchyCandidates
                    .Concat(boundaryCandidates)
                    .Concat(contentCandidates)
                    .OrderBy(p => p.DocumentOrder)
                    .ToList();

                AddStratifiedSample(fallbackPool, TargetInspectionCount - selected.Count);
            }

            var orderedSelection = selected
                .OrderBy(p => p.DocumentOrder)
                .Take(TargetInspectionCount)
                .ToList();

            for (int i = 0; i < orderedSelection.Count; i++)
            {
                orderedSelection[i].Id = $"REV-{i + 1:D2}";
                _reviewPoints.Add(orderedSelection[i]);
            }
        }

        public async Task SaveAsync()
        {
            if (_loadedDocument == null || !_isTaggingCompleted || _stagedVaultResult == null || string.IsNullOrEmpty(_stagedVaultPath) || !File.Exists(_stagedVaultPath))
            {
                ShowWarningNotification(
                    LocalizedResourceHelper.GetString("Notif_Aud_ValidationWarning_Title"),
                    LocalizedResourceHelper.GetString("Notif_Aud_CompleteExtractionTagging_Msg1")
                );
                return;
            }

            SyncFromViewRequested?.Invoke();

            if (string.IsNullOrWhiteSpace(ApproverName))
            {
                ShowWarningNotification(
                    LocalizedResourceHelper.GetString("Notif_Aud_ValidationWarning_Title"),
                    LocalizedResourceHelper.GetString("Notif_Aud_EnterApprover_Msg1")
                );
                FocusApproverRequested?.Invoke();
                return;
            }

            if (string.IsNullOrEmpty(_selectedSignatureFilePath) || !File.Exists(_selectedSignatureFilePath))
            {
                ShowWarningNotification(
                    LocalizedResourceHelper.GetString("Notif_Aud_ValidationWarning_Title"),
                    LocalizedResourceHelper.GetString("Notif_Aud_UploadSignature_Msg1")
                );
                return;
            }

            try
            {
                string targetDirectory = GetAppStorageFolder();
                Directory.CreateDirectory(targetDirectory);

                string safeBaseName = BuildSanitizedVaultBaseName();
                string finalVaultPath = Path.Combine(targetDirectory, $"{safeBaseName}.isovault");

                if (File.Exists(finalVaultPath))
                {
                    bool confirmedOverwrite = ShowWarningConfirmation(
                        LocalizedResourceHelper.GetString("Notif_Aud_OverwriteVault_Title"),
                        string.Format(
                            LocalizedResourceHelper.GetString("Notif_Aud_OverwriteVault_Msg1"),
                            Path.GetFileName(finalVaultPath)
                        )
                    );
                    if (!confirmedOverwrite)
                    {
                        return;
                    }
                }

                File.Copy(_stagedVaultPath, finalVaultPath, overwrite: true);

                SaveApprovalMetadata(finalVaultPath, _stagedVaultResult);
                _isCurrentSessionSaved = true;
                LoadSavedPdfsOnStartup();

                ShowInfoNotification(
                    LocalizedResourceHelper.GetString("Notif_Aud_SaveComplete_Title"),
                    string.Format(
                        LocalizedResourceHelper.GetString("Notif_Aud_SaveComplete_Msg1"),
                        finalVaultPath,
                        _stagedVaultResult.Sha256
                    )
                );
            }
            catch (Exception ex)
            {
                ShowDestructiveNotification(
                    LocalizedResourceHelper.GetString("Notif_Aud_Ex_Save_Title"),
                    ex.Message
                );
            }
        }

        private void SaveApprovalMetadata(string savedVaultPath, VaultBuildResult vaultResult)
        {
            string approvalsFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "RQSapp",
                "Approvals"
            );
            Directory.CreateDirectory(approvalsFolder);

            string sigExt = Path.GetExtension(_selectedSignatureFilePath);
            string uniqueSigName = $"sig_{DateTime.Now:yyyyMMdd_HHmmss}{sigExt}";
            string destinationSigPath = Path.Combine(approvalsFolder, uniqueSigName);
            File.Copy(_selectedSignatureFilePath, destinationSigPath, overwrite: true);

            int.TryParse(EditionYearText?.Trim(), out int editionYear);

            var record = new ExtractionApprovalRecord
            {
                NormFileName = Path.GetFileName(_currentPdfPath),
                IsoCode = IsoCode?.Trim(),
                EditionYear = editionYear,
                Language = NormLanguage,
                ApproverName = ApproverName.Trim(),
                SignatureFileName = uniqueSigName,
                ApprovalTimestampUtc = DateTime.UtcNow,
                VaultFileName = Path.GetFileName(savedVaultPath),
                VaultSha256 = vaultResult.Sha256,
                ClausesCount = vaultResult.ClausesCount,
                EditsAppliedCount = _lastEditsAppliedCount
            };

            string manifestPath = Path.Combine(approvalsFolder, "approvals_manifest.json");
            List<ExtractionApprovalRecord> manifest = new();

            if (File.Exists(manifestPath))
            {
                try
                {
                    string existingJson = File.ReadAllText(manifestPath);
                    manifest = JsonSerializer.Deserialize<List<ExtractionApprovalRecord>>(existingJson) ?? new();
                }
                catch { }
            }

            manifest.Add(record);

            string updatedManifest = JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(manifestPath, updatedManifest);
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string propertyName = null)
        {
            if (EqualityComparer<T>.Default.Equals(field, value)) return false;
            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
            return true;
        }

        private string _remainingNormsBadgeText = "15 norms remaining";
        public string RemainingNormsBadgeText
        {
            get => _remainingNormsBadgeText;
            private set => SetProperty(ref _remainingNormsBadgeText, value);
        }

        private bool _isUsingCourtesyNorms;
        public bool IsUsingCourtesyNorms
        {
            get => _isUsingCourtesyNorms;
            private set => SetProperty(ref _isUsingCourtesyNorms, value);
        }

        private void OnCloudTelemetryUpdated(object? sender, CloudTelemetrySnapshot snapshot)
        {
            var dispatcher = System.Windows.Application.Current?.Dispatcher;
            if (dispatcher != null && !dispatcher.CheckAccess())
            {
                dispatcher.Invoke(() => ApplyNormTelemetry(snapshot));
                return;
            }

            ApplyNormTelemetry(snapshot);
        }

        private void ApplyNormTelemetry(CloudTelemetrySnapshot snapshot)
        {
            int standardRemaining = Math.Max(0, snapshot.NormsLimit - snapshot.NormsUsed);
            if (standardRemaining > 0)
            {
                IsUsingCourtesyNorms = false;
                RemainingNormsBadgeText = $"{standardRemaining} of {snapshot.NormsLimit} norms remaining";
            }
            else
            {
                IsUsingCourtesyNorms = true;
                RemainingNormsBadgeText = $"Courtesy buffer active • {snapshot.NormsGraceRemaining} extra norms remaining";
            }
        }
    }

    public class RelayCommand : ICommand
    {
        private readonly Action _execute;
        public RelayCommand(Action execute) => _execute = execute;
        public event EventHandler CanExecuteChanged { add { } remove { } }
        public bool CanExecute(object parameter) => true;
        public void Execute(object parameter) => _execute();
    }
}