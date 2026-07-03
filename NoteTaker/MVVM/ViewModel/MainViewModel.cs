using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NoteTaker.Services;
using System;
using System.Threading.Tasks;
using System.Windows;

namespace NoteTaker.MVVM.ViewModel
{
    public partial class MainViewModel : ObservableObject
    {
        private readonly ISpeechToTextService _speechToTextService;

        [ObservableProperty]
        private string _noteContent = string.Empty;

        [ObservableProperty]
        private string _statusText = "Ready";

        [ObservableProperty]
        private string _actionButtonText = "Start Note Taker";

        [ObservableProperty]
        private bool _isBusy;

        public MainViewModel() : this(new WhisperSpeechToTextService())
        {
        }

        public MainViewModel(ISpeechToTextService speechToTextService)
        {
            _speechToTextService = speechToTextService;
            _speechToTextService.TranscriptReceived += OnTranscriptReceived;
            _speechToTextService.ErrorOccurred += OnErrorOccurred;
        }

        [RelayCommand]
        private async Task StartAINote()
        {
            if (IsBusy)
            {
                return;
            }

            try
            {
                IsBusy = true;

                if (_speechToTextService.IsListening)
                {
                    StatusText = "Stopping...";
                    await _speechToTextService.StopAsync();
                    StatusText = "Stopped";
                    ActionButtonText = "Start Note Taker";
                    return;
                }

                StatusText = "Loading model (first run downloads it — may take a minute)...";
                await _speechToTextService.StartAsync();
                StatusText = "Listening...";
                ActionButtonText = "Stop";
            }
            catch (Exception ex)
            {
                StatusText = $"Error: {ex.Message}";
                MessageBox.Show(ex.Message, "Speech-to-text error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                IsBusy = false;
            }
        }

        private void OnTranscriptReceived(object? sender, string text)
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                NoteContent += (string.IsNullOrEmpty(NoteContent) ? string.Empty : " ") + text;
            });
        }

        private void OnErrorOccurred(object? sender, Exception ex)
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                StatusText = $"Error: {ex.Message}";
            });
        }
    }
}
