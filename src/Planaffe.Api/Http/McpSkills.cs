using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

namespace Planaffe.Api.Http;

/// <summary>The single-file skills shipped with this version of the instance.</summary>
internal sealed record McpSkill(string Uri, string Name, string Description, string Text, string Digest, int Size)
{
    internal const string Extension = "io.modelcontextprotocol/skills";
    private const string Mime = "text/markdown";

    internal static IReadOnlyDictionary<string, McpSkill> Catalog { get; } = Load();

    internal JsonObject Entry() => new()
    {
        ["uri"] = Uri,
        ["frontmatter"] = new JsonObject { ["name"] = Name, ["description"] = Description },
        ["resources"] = new JsonArray(new JsonObject { ["uri"] = Uri, ["digest"] = Digest, ["size"] = Size }),
    };

    internal JsonObject Resource() => new()
    {
        ["uri"] = Uri,
        ["name"] = Name,
        ["description"] = Description,
        ["mimeType"] = Mime,
        ["size"] = Size,
    };

    internal JsonObject Content() => new() { ["uri"] = Uri, ["mimeType"] = Mime, ["text"] = Text };

    private static SortedDictionary<string, McpSkill> Load()
    {
        const string prefix = "planaffe.skills.";
        var catalog = new SortedDictionary<string, McpSkill>(StringComparer.Ordinal);
        var assembly = typeof(McpSkill).Assembly;
        foreach (var file in assembly.GetManifestResourceNames().Where(name => name.StartsWith(prefix, StringComparison.Ordinal)))
        {
            using var stream = assembly.GetManifestResourceStream(file)!;
            using var buffer = new MemoryStream();
            stream.CopyTo(buffer);
            var bytes = buffer.ToArray();
            var text = new UTF8Encoding(false, true).GetString(bytes);
            // The six authored documents use two single-line plain YAML scalars.
            // Fail on a different header so a manifest can never silently omit metadata.
            using var lines = new StringReader(text);
            if (lines.ReadLine() != "---" || lines.ReadLine() is not { } nameLine || !nameLine.StartsWith("name: ", StringComparison.Ordinal)
                || lines.ReadLine() is not { } descriptionLine || !descriptionLine.StartsWith("description: ", StringComparison.Ordinal)
                || lines.ReadLine() != "---")
                throw new InvalidDataException($"Unsupported skill header in {file}.");

            var name = nameLine[6..];
            var description = descriptionLine[13..];
            if (file[prefix.Length..].Replace('\\', '/') != $"{name}/SKILL.md" || description.Length == 0)
                throw new InvalidDataException($"Invalid skill metadata in {file}.");

            var uri = $"skill://{name}/SKILL.md";
            catalog.Add(uri, new(uri, name, description, text, "sha256:" + Convert.ToHexStringLower(SHA256.HashData(bytes)), bytes.Length));
        }
        return catalog;
    }
}
