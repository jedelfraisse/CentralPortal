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
		var all = manifests.ToList();
		// Core parts are in every build, whatever else is loaded.
		foreach (var core in CoreManifests())
			if (!all.Any(m => string.Equals(m.ToolName, core.ToolName, StringComparison.OrdinalIgnoreCase)))
				all.Add(core);
		foreach (var manifest in all)
		{
			Validate(manifest);
			var assembly = manifest.GetType().Assembly;
			tools.Add(new RegisteredTool(manifest, assembly));
		}

		var duplicate = tools.GroupBy(t => t.Name, StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1);
		if (duplicate is not null)
			throw new InvalidOperationException($"Two tools are named '{duplicate.Key}'.");

		Tools = tools.OrderBy(t => t.Manifest.DisplayName, StringComparer.OrdinalIgnoreCase).ToList();
		_byName = Tools.ToDictionary(t => t.Name, StringComparer.OrdinalIgnoreCase);
		Assemblies = Tools.Where(t => !t.Manifest.IsCore).Select(t => t.Assembly).Distinct().ToList();

		foreach (var tool in Tools)
			foreach (var required in tool.Manifest.Requires)
				if (!_byName.ContainsKey(required))
					throw new InvalidOperationException($"Tool '{tool.Name}' requires '{required}', which isn't in this build.");
	}

	public static IEnumerable<IToolManifest> CoreManifests() => [new WebsiteManifest()];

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

// A tool whose code is in this build. What visitors read about it (name,
// summary, about, features, help) is its ToolListing row, matched by ToolName.
public sealed record RegisteredTool(IToolManifest Manifest, Assembly Assembly)
{
	public string Name => Manifest.ToolName;

	// The public page: /tools/<toolname>, lower case.
	public string PageSlug => Manifest.ToolName.ToLowerInvariant();
}

// Markdown for tool pages (ToolListing.AboutMarkdown, HelpMarkdown). Raw HTML
// is turned off, so text typed in Global Admin can't add scripts.
public static class ToolMarkdown
{
	private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
		.UseAdvancedExtensions()
		.DisableHtml()
		.Build();

	public static string ToHtml(string? markdown) =>
		string.IsNullOrWhiteSpace(markdown) ? string.Empty : Markdown.ToHtml(markdown, Pipeline);
}
