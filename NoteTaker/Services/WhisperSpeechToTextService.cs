using NAudio.CoreAudioApi;
using NAudio.Wave;
using Whisper.net;
using Whisper.net.Ggml;

namespace NoteTaker.Services
{
    /// <summary>Mixes microphone input with system playback (loopback) so it can hear both sides of a call or a played video.</summary>
    public sealed class WhisperSpeechToTextService : ISpeechToTextService
    {
        private const int SampleRate = 16000;
        private static readonly TimeSpan ChunkDuration = TimeSpan.FromSeconds(2);
        private static readonly int ChunkSampleCount = (int)(SampleRate * ChunkDuration.TotalSeconds);

        private readonly GgmlType _modelType;

        private WhisperFactory? _factory;
        private WhisperProcessor? _processor;
        private ResampledAudioSource? _micSource;
        private ResampledAudioSource? _systemSource;
        private CancellationTokenSource? _cts;
        private Task? _mixerTask;

        public event EventHandler<string>? TranscriptReceived;
        public event EventHandler<Exception>? ErrorOccurred;

        public bool IsListening { get; private set; }

        public WhisperSpeechToTextService(GgmlType modelType = GgmlType.BaseEn)
        {
            _modelType = modelType;
        }

        public async Task StartAsync(CancellationToken cancellationToken = default)
        {
            if (IsListening)
            {
                return;
            }

            var modelPath = await WhisperModelProvider.EnsureModelAsync(_modelType, cancellationToken);

            _factory = WhisperFactory.FromPath(modelPath);
            _processor = _factory.CreateBuilder()
                .WithLanguage("en")
                .WithThreads(Math.Max(1, Environment.ProcessorCount - 1))
                .Build();

            _micSource = new ResampledAudioSource(new WasapiCapture(), SampleRate);
            _systemSource = new ResampledAudioSource(new WasapiLoopbackCapture(), SampleRate);
            _micSource.ErrorOccurred += OnSourceError;
            _systemSource.ErrorOccurred += OnSourceError;

            _cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            _mixerTask = Task.Run(() => MixAndTranscribeLoopAsync(_cts.Token), CancellationToken.None);

            _micSource.Start();
            _systemSource.Start();

            IsListening = true;
        }

        public async Task StopAsync()
        {
            if (!IsListening)
            {
                return;
            }
            IsListening = false;

            _micSource?.Stop();
            _systemSource?.Stop();

            _cts?.Cancel();
            if (_mixerTask != null)
            {
                try
                {
                    await _mixerTask;
                }
                catch (OperationCanceledException)
                {
                }
            }

            _micSource?.Dispose();
            _micSource = null;
            _systemSource?.Dispose();
            _systemSource = null;

            _processor?.Dispose();
            _processor = null;
            _factory?.Dispose();
            _factory = null;
        }

        private void OnSourceError(object? sender, Exception ex)
        {
            ErrorOccurred?.Invoke(this, ex);
        }

        private async Task MixAndTranscribeLoopAsync(CancellationToken cancellationToken)
        {
            var micBuffer = new float[ChunkSampleCount];
            var systemBuffer = new float[ChunkSampleCount];
            var mixedBuffer = new float[ChunkSampleCount];

            try
            {
                while (!cancellationToken.IsCancellationRequested)
                {
                    await Task.Delay(ChunkDuration, cancellationToken);

                    var micRead = _micSource!.Read(micBuffer, ChunkSampleCount);
                    var systemRead = _systemSource!.Read(systemBuffer, ChunkSampleCount);

                    if (micRead == 0 && systemRead == 0)
                    {
                        continue;
                    }

                    for (var i = 0; i < ChunkSampleCount; i++)
                    {
                        var micValue = i < micRead ? micBuffer[i] : 0f;
                        var systemValue = i < systemRead ? systemBuffer[i] : 0f;
                        mixedBuffer[i] = Math.Clamp(micValue + systemValue, -1f, 1f);
                    }

                    await foreach (var segment in _processor!.ProcessAsync(mixedBuffer, cancellationToken))
                    {
                        var text = segment.Text.Trim();
                        if (text.Length > 0)
                        {
                            TranscriptReceived?.Invoke(this, text);
                        }
                    }
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                ErrorOccurred?.Invoke(this, ex);
            }
        }

        public async ValueTask DisposeAsync()
        {
            await StopAsync();
        }
    }
}
