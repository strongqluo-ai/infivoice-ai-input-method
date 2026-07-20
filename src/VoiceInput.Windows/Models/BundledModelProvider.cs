using System.IO;
using System.Text.Json;
using VoiceInput.Core.Contracts;
using VoiceInput.Core.Models;

namespace VoiceInput.Windows.Models;

public sealed class BundledModelProvider : IModelProvider
{
    private readonly string _directory;
    private readonly string _manifestPath;
    private readonly Sha256ModelValidator _validator = new();

    public BundledModelProvider(string directory)
    {
        _directory = directory;
        _manifestPath = Path.Combine(directory, "manifest.json");
    }

    public ModelInfo GetInstalledModelInfo() =>
        new("sensevoice-small-int8", "SenseVoice Small INT8", "sherpa-onnx", _directory);

    public async Task<ModelValidationResult> ValidateAsync(CancellationToken cancellationToken = default)
    {
        if (!File.Exists(_manifestPath))
        {
            return new ModelValidationResult(false, new[] { "缺少模型清单 manifest.json。" });
        }

        try
        {
            await using var stream = File.OpenRead(_manifestPath);
            var manifest = await JsonSerializer.DeserializeAsync<ModelManifest>(stream,
                new JsonSerializerOptions(JsonSerializerDefaults.Web), cancellationToken);
            if (manifest is null || manifest.Files is null)
                return new ModelValidationResult(false, new[] { "模型清单格式无效。" });

            var required = new[] { "model.int8.onnx", "tokens.txt", "MODEL_LICENSE" };
            var declared = manifest.Files.Select(file => file.RelativePath).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var errors = required.Where(file => !declared.Contains(file))
                .Select(file => $"模型清单未声明必要文件：{file}").ToList();
            var hashes = await _validator.ValidateAsync(manifest, _directory, cancellationToken);
            errors.AddRange(hashes.Errors);
            return errors.Count == 0 ? ModelValidationResult.Valid : new ModelValidationResult(false, errors);
        }
        catch (JsonException)
        {
            return new ModelValidationResult(false, new[] { "模型清单 JSON 已损坏。" });
        }
        catch (IOException exception)
        {
            return new ModelValidationResult(false, new[] { $"无法读取模型文件：{exception.Message}" });
        }
    }
}
