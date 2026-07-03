namespace NoteTaker.Services
{
    public interface ISpeechToTextService : IAsyncDisposable
    {
        event EventHandler<string>? TranscriptReceived;
        event EventHandler<Exception>? ErrorOccurred;

        bool IsListening { get; }

        Task StartAsync(CancellationToken cancellationToken = default);
        Task StopAsync();
    }
}
