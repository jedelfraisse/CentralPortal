using System.Reflection;
using Markdig;

namespace SiteEngine.Tools;

// Every tool this build knows about, found at startup from the assemblies
// WebApp's build lists with [ToolAssembly] (md/ToolsArchitecture.md §5).
// Singleton; nothing here touches the database.
public sealed class ToolRegistry
{
	private readonly Dictionary<string, RegisteredTool> _byName;

	public IReadOnlyList<RegisteredTool> Tools { get; }

	// For the Router and MapRazorComponents, so the tools' @page components resolve.
	public IReadOnlyList<Assembly> Assemblies { get; }

	public ToolRegistry(IEnumerable<IToolManifest> manifests)
	{
		var tools = new List<RegisteredTool>();
		foreach (var manifest in manifests)
		{
			Validate(manifest);
			var assembly = manifest.GetType().Assembly;
			tools.Add(new RegisteredTool(
				manifest,
				assembly,
				ToolDocument.Load(assembly, "about.md"),
				ToolDocument.Load(assembly, "help.md")));
		}

		var duplicate = tools.GroupBy(t => t.Name, StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1);
		if (duplicate is not null)
			throw new InvalidOperationException($"Two tools are named '{duplicate.Key}'.");

		Tools = tools.OrderBy(t => t.Manifest.DisplayName, StringComparer.OrdinalIgnoreCase).ToList();
		_byName = Tools.ToDictionary(t => t.Name, StringComparer.OrdinalIgnoreCase);
		Assemblies = Tools.Select(t => t.Assembly).Distinct().ToList();

		foreach (var tool in Tools)
			foreach (var required in tool.Manifest.Requires)
				if (!_byName.ContainsKey(required))
					throw new InvalidOperationException($"Tool '{tool.Name}' requires '{required}', which isn't in this build.");
	}

	public RegisteredTool? Find(string? toolName) =>
		toolName is not null && _byName.TryGetValue(toolName, out var tool) ? tool : null;

	// Loads the assemblies named by [ToolAssembly] on the host (WebApp's)
	// assembly and creates each IToolManifest found in them.
	public static ToolRegistry FromHostAssembly(Assembly host)
	{
		var manifests = new List<IToolManifest>();
		foreach (var attribute in host.GetCustomAttributes<ToolAssemblyAttribute>())
		{
			var assembly = Assembly.Load(new AssemblyName(attribute.AssemblyName));
			manifests.AddRange(ManifestsIn(assembly));
		}
		return new ToolRegistry(manifests);
	}

	public static IEnumerable<IToolManifest> ManifestsIn(Assembly assembly) =>
		assembly.GetTypes()
			.Where(t => typeof(IToolManifest).IsAssignableFrom(t) && t is { IsClass: true, IsAbstract: false })
			.Select(t => (IToolManifest)Activator.CreateInstance(t)!);

	private static void Validate(IToolManifest manifest)
	{
		if (string.IsNullOrWhiteSpace(manifest.ToolName) || !manifest.ToolName.All(char.IsAsciiLetterOrDigit))
			throw new InvalidOperationException($"Tool name '{manifest.ToolName}' must be letters and digits only.");

		foreach (var permission in manifest.Permissions)
			if (!permission.Key.StartsWith(manifest.ToolName + ".", StringComparison.Ordinal))
				throw new InvalidOperationException($"Permission '{permission.Key}' must start with '{manifest.ToolName}.'.");
	}
}

public sealed record RegisteredTool(IToolManifest Manifest, Assembly Assembly, ToolDocument? About, ToolDocument? Help)
{
	public string Name => Manifest.ToolName;

	// The public page: /tools/<toolname>, lower case.
	public string PageSlug => Manifest.ToolName.ToLowerInvariant();

	// Shown on /portal-tools and in /api/tools when about.md says listed: true.
	public bool Listed => About?.Get("listed") is { } listed && bool.TryParse(listed, out var yes) && yes;
}

// A tool's about.md or help.md: optional "---" front matter of "key: value"
// lines, then Markdown. Embedded in the tool's assembly (LogicalName about.md
// / help.md) so the text ships with the code it describes.
public sealed class ToolDocument
{
	private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
		.UseAdvancedExtensions()
		.DisableHtml()
		.Build();

	private readonly Dictionary<string, string> _frontMatter;

	public string Markdown { get; }
	public string Html { get; }

	public ToolDocument(string text)
	{
		(_frontMatter, Markdown) = Split(text);
		Html = Markdig.Markdown.ToHtml(Markdown, Pipeline);
	}

	public string? Get(string key) => _frontMatter.TryGetValue(key, out var value) ? value : null;

	public static ToolDocument? Load(Assembly assembly, string resourceName)
	{
		using var stream = assembly.GetManifestResourceStream(resourceName);
		if (stream is null)
			return null;
		using var reader = new StreamReader(stream);
		return new ToolDocument(reader.ReadToEnd());
	}

	private static (Dictionary<string, string>, string) Split(string text)
	{
		var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		var lines = text.Replace("\r\n", "\n").Split('\n');
		if (lines.Length == 0 || lines[0].Trim() != "---")
			return (values, text);

		var end = Array.FindIndex(lines, 1, l => l.Trim() == "---");
		if (end < 0)
			return (values, text);

		foreach (var line in lines[1..end])
		{
			var colon = line.IndexOf(':');
			if (colon > 0)
				values[line[..colon].Trim()] = line[(colon + 1)..].Trim();
		}
		return (values, string.Join('\n', lines[(end + 1)..]).TrimStart('\n'));
	}
}
