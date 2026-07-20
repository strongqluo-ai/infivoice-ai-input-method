using System.Text.RegularExpressions;
using VoiceInput.Core.Contracts;

namespace VoiceInput.Core.Processing;

public sealed record RecognitionResult(string Text, string? Language = null, float? Confidence = null);

public sealed record GlossaryEntry(
    string SpokenForm,
    string WrittenForm,
    bool CaseSensitive = false,
    bool Enabled = true);

public sealed record TextProcessingOptions(IReadOnlyList<GlossaryEntry> Glossary)
{
    public static TextProcessingOptions Empty { get; } = new(Array.Empty<GlossaryEntry>());
}

public sealed partial class DeterministicTextPostProcessor : ITextPostProcessor
{
    public string Process(RecognitionResult result, TextProcessingOptions options)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(options);

        var text = AngleTagRegex().Replace(result.Text, string.Empty);
        text = EventTagRegex().Replace(text, string.Empty);
        text = SpaceBeforePunctuationRegex().Replace(text, "$1");
        text = SpaceAfterOpeningPunctuationRegex().Replace(text, "$1");
        text = CjkBoundaryWhitespaceRegex().Replace(text, string.Empty);
        text = MultiWhitespaceRegex().Replace(text, " ");
        text = RepeatedWordRegex().Replace(text, "${word}");
        text = ApplyGlossary(text, options.Glossary);
        return text.Trim();
    }

    private static string ApplyGlossary(string text, IReadOnlyList<GlossaryEntry> glossary)
    {
        var entries = glossary
            .Where(entry => entry.Enabled && !string.IsNullOrWhiteSpace(entry.SpokenForm))
            .GroupBy(entry => (entry.SpokenForm, entry.CaseSensitive))
            .Select(group => group.First())
            .OrderByDescending(entry => entry.SpokenForm.Length)
            .ToArray();

        if (entries.Length == 0) return text;

        var indexedEntries = entries.Select((entry, index) => (Entry: entry, Group: $"g{index}")).ToArray();
        var pattern = string.Join("|", indexedEntries.Select(item => $"(?<{item.Group}>" + Regex.Escape(item.Entry.SpokenForm) + ")"));
        var regex = new Regex(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        return regex.Replace(text, match =>
        {
            foreach (var item in indexedEntries)
            {
                var entry = item.Entry;
                var group = match.Groups[item.Group];
                if (!group.Success) continue;
                if (entry.CaseSensitive && !string.Equals(group.Value, entry.SpokenForm, StringComparison.Ordinal))
                {
                    return group.Value;
                }

                return entry.WrittenForm;
            }

            return match.Value;
        });
    }

    [GeneratedRegex(@"<\|[^|>]+\|>", RegexOptions.CultureInvariant)]
    private static partial Regex AngleTagRegex();

    [GeneratedRegex(@"\[(?:Speech|Music|Noise|Laughter|Applause)\]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EventTagRegex();

    [GeneratedRegex(@"(?<word>[\p{L}\p{N}]{1,32})(?:\s+\k<word>)+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RepeatedWordRegex();

    [GeneratedRegex(@"\s+([，。！？；：、,.!?;:])", RegexOptions.CultureInvariant)]
    private static partial Regex SpaceBeforePunctuationRegex();

    [GeneratedRegex(@"([（(【\[])\s+", RegexOptions.CultureInvariant)]
    private static partial Regex SpaceAfterOpeningPunctuationRegex();

    [GeneratedRegex(@"(?<=[，。！？；：、])\s+(?=[\p{L}\p{N}])|(?<=[\p{L}\p{N}])\s+(?=[，。！？；：、])", RegexOptions.CultureInvariant)]
    private static partial Regex CjkBoundaryWhitespaceRegex();

    [GeneratedRegex(@"[ \t]{2,}", RegexOptions.CultureInvariant)]
    private static partial Regex MultiWhitespaceRegex();
}
