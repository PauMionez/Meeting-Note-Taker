using System.IO;
using Whisper.net.Ggml;

namespace NoteTaker.Services
{
    public static class WhisperModelProvider
    {
        public static async Task<string> EnsureModelAsync(GgmlType modelType, CancellationToken cancellationToken = default)
        {
            // Lives next to the exe (bin\Debug or bin\Release) so it's easy to find —
            // note this gets wiped by "Clean Solution" / dotnet clean, unlike %LocalAppData%.
            var modelsDir = Path.Combine(AppContext.BaseDirectory, "NoteModel");
            Directory.CreateDirectory(modelsDir);

            var modelPath = Path.Combine(modelsDir, $"ggml-{modelType}.bin");
            if (File.Exists(modelPath))
            {
                return modelPath;
            }

            // First run only — subsequent launches load the cached file, no network needed.
            await using var modelStream = await WhisperGgmlDownloader.Default
                .GetGgmlModelAsync(modelType, QuantizationType.NoQuantization, cancellationToken);
            await using var fileStream = File.Create(modelPath);
            await modelStream.CopyToAsync(fileStream, cancellationToken);

            return modelPath;
        }
    }
}
