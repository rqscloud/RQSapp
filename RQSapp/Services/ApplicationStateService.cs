using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Text.Json;
using RQSapp.Core.Studies;

namespace RQSapp.Services
{
    public class ApplicationStateService : INotifyPropertyChanged
    {
        private IStudy? _currentStudy;
        private string? _currentFilePath;

        // Stores snapshots per specific study instance for isolated dirty checking
        private readonly Dictionary<IStudy, string> _snapshots = new();

        /// <summary>
        /// Represents the study in the currently active/selected tab.
        /// </summary>
        public IStudy? CurrentStudy
        {
            get => _currentStudy;
            set
            {
                if (_currentStudy != value)
                {
                    _currentStudy = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CurrentStudy)));
                }
            }
        }

        public string? CurrentFilePath
        {
            get => _currentFilePath;
            set
            {
                _currentFilePath = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CurrentFilePath)));
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        /// <summary>
        /// Captures a baseline snapshot for a specific study tab.
        /// </summary>
        public void CaptureSnapshot(IStudy? study = null)
        {
            var target = study ?? _currentStudy;
            if (target != null)
            {
                _snapshots[target] = JsonSerializer.Serialize(target, target.GetType());
                target.IsDirty = false;
            }
        }

        /// <summary>
        /// Checks if a specific study tab has unsaved changes.
        /// </summary>
        public bool CheckIfDirty(IStudy? study = null)
        {
            var target = study ?? _currentStudy;
            if (target == null) return false;

            if (!_snapshots.TryGetValue(target, out var originalSnapshot))
            {
                return false;
            }

            string currentSnapshot = JsonSerializer.Serialize(target, target.GetType());
            bool hasChanges = currentSnapshot != originalSnapshot;

            target.IsDirty = hasChanges;
            return hasChanges;
        }

        /// <summary>
        /// Removes tracking for a closed tab to avoid memory leaks.
        /// </summary>
        public void RemoveSnapshot(IStudy study)
        {
            if (study != null)
            {
                _snapshots.Remove(study);
            }
        }
    }
}