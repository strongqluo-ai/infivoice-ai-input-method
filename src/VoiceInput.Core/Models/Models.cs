using System.Security.Cryptography;
using VoiceInput.Core.Contracts;

namespace VoiceInput.Core.Models;

public sealed record ModelFile(string RelativePath, string Sha256);

public sealed record ModelManifest(string Id, IReadOnlyList<ModelFile> Files);

public sealed record ModelInfo(string Id, string DisplayName, string Version, string Directory);

public sealed record ModelValidationResult(bool IsValid, IReadOnlyList<string> Errors)
{
    public static ModelValidationResult Valid { get; } = new(true, Array.Empty<string>());
}

public sealed class Sha256ModelValidator
{
    public async Task<ModelValidationResult> ValidateAsync(
        ModelManifest manifest,
        string modelDirectory,
        CancellationToken cancellationToken = default)
    {
        var errors = new List<string>();

        foreach (var file in manifest.Files)
        {
            var fullPath = Path.GetFullPath(Path.Combine(modelDirectory, file.RelativePath));
            var root = Path.GetFullPath(modelDirectory) + Path.DirectorySeparatorChar;
            if (!fullPath.StartsWith(root, StringComparison.Ordinal))
            {
                errors.Add($"Model path escapes model directory: {file.RelativePath}");
                continue;
            }

            if (!File.Exists(fullPath))
            {
                errors.Add($"Missing model file: {file.RelativePath}");
                continue;
            }

            await using var stream = File.OpenRead(fullPath);
            var actual = Convert.ToHexString(await SHA256.HashDataAsync(stream, cancellationToken));
            if (!string.Equals(actual, file.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                errors.Add($"SHA-256 mismatch for {file.RelativePath}.");
            }
        }

        return errors.Count == 0 ? ModelValidationResult.Valid : new ModelValidationResult(false, errors);
    }
}
