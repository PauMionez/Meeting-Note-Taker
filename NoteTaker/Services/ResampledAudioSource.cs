using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace NoteTaker.Services
{
    /// <summary>Wraps a raw NAudio capture device and exposes it as mono float samples at a fixed sample rate.</summary>
    internal sealed class ResampledAudioSource : IDisposable
    {
        private readonly IWaveIn _capture;
        private readonly BufferedWaveProvider _buffer;
        private readonly ISampleProvider _resampled;

        public event EventHandler<Exception>? ErrorOccurred;

        public ResampledAudioSource(IWaveIn capture, int targetSampleRate)
        {
            _capture = capture;

            _buffer = new BufferedWaveProvider(capture.WaveFormat)
            {
                DiscardOnBufferOverflow = true,
                BufferDuration = TimeSpan.FromSeconds(10),
                ReadFully = true, // pad with silence on underrun so Read() always returns the requested count
            };

            ISampleProvider sampleProvider = _buffer.ToSampleProvider();
            if (sampleProvider.WaveFormat.Channels > 1)
            {
                sampleProvider = sampleProvider.ToMono(0.5f, 0.5f);
            }
            _resampled = new WdlResamplingSampleProvider(sampleProvider, targetSampleRate);

            _capture.DataAvailable += OnDataAvailable;
            _capture.RecordingStopped += OnRecordingStopped;
        }

        public void Start() => _capture.StartRecording();

        public void Stop() => _capture.StopRecording();

        public int Read(float[] buffer, int count) => _resampled.Read(buffer, 0, count);

        private void OnDataAvailable(object? sender, WaveInEventArgs e)
        {
            _buffer.AddSamples(e.Buffer, 0, e.BytesRecorded);
        }

        private void OnRecordingStopped(object? sender, StoppedEventArgs e)
        {
            if (e.Exception != null)
            {
                ErrorOccurred?.Invoke(this, e.Exception);
            }
        }

        public void Dispose()
        {
            _capture.DataAvailable -= OnDataAvailable;
            _capture.RecordingStopped -= OnRecordingStopped;
            _capture.Dispose();
        }
    }
}
