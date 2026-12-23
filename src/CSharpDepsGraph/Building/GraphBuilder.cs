using Microsoft.CodeAnalysis;
using Microsoft.Extensions.Logging;
using System.Globalization;
using CSharpDepsGraph.Building.Entities;
using System.Data;
using CSharpDepsGraph.Building.Services;
using CSharpDepsGraph.Tools;
using CSharpDepsGraph.Building.Parsing;

namespace CSharpDepsGraph.Building;

/// <summary>
/// <see cref="IGraph"/> builder
/// </summary>
public sealed class GraphBuilder
{
    private readonly ILogger _logger;
    private readonly IFilter _filter;
    private readonly Metrics _metrics;
    private readonly BuildingData _graphData;
    private readonly CultureInfo _cultureInfo;
    private readonly ILoggerFactory _loggerFactory;
    private readonly GeneratedCodeDetector _generatedCodeDetector;

    /// <summary>
    /// Initializes a new instance of the <see cref="GraphBuilder"/> class.
    /// </summary>
    public GraphBuilder(
        ILoggerFactory loggerFactory,
        GraphBuildOptions options,
        CultureInfo? cultureInfo = null
        )
    {
        _loggerFactory = loggerFactory;
        _cultureInfo = cultureInfo ?? CultureInfo.CurrentCulture;

        _logger = _loggerFactory.CreateLogger<GraphBuilder>();
        _metrics = new();
        _generatedCodeDetector = new(options);

        var symbolComparer = new SymbolComparer(options);

        _filter = new Filter(options, symbolComparer);

        _graphData = new(
            _metrics,
            symbolComparer,
            SymbolUidGenerator.Create(options)
            );
    }

    /// <summary>
    /// Build code graph
    /// </summary>
    public async Task<IGraph> Run(IEnumerable<Project> projects, CancellationToken cancellationToken)
    {
        using var loggerScope = _logger.BeginProcessScope();

        _metrics.BeginScope(_logger);

        foreach (var project in projects)
        {
            await HandleProject(project, cancellationToken);
        }

        BuildLinks();

        _metrics.EndScope();

        return new Graph()
        {
            Root = _graphData.Root,
            Links = _graphData.Links
        };
    }

    private void BuildLinks()
    {
        new LinkBuilder(
            _loggerFactory.CreateLogger<LinkBuilder>(),
            _metrics,
            _graphData,
            _generatedCodeDetector
            )
            .Run();

    }

    private async Task HandleProject(Project project, CancellationToken cancellationToken)
    {
        if (!project.SupportsCompilation)
        {
            return;
        }

        using var loggerScope = _logger.BeginProcessScope("Project: {project}", project.Name);
        _metrics.BeginScope(_logger);

        _logger.LogInformation("Starting analysis...");

        await _generatedCodeDetector.PrepareProjectAsync(project, cancellationToken);

        var projectPath = project.FilePath ?? $"{project.Name}.dll";

        var compilation = await GetCompilation(project, cancellationToken);
        foreach (var syntaxTree in compilation.SyntaxTrees)
        {
            var generatedFileKind = _generatedCodeDetector.GetFileKind(syntaxTree, cancellationToken);
            if (generatedFileKind == GeneratedFileKind.Hidden)
            {
                continue;
            }

            HandleSyntax(
                syntaxTree,
                compilation,
                generatedFileKind != GeneratedFileKind.None,
                projectPath,
                cancellationToken
            );
        }

        _metrics.EndScope();
    }

    private void HandleSyntax(
        SyntaxTree syntaxTree,
        Compilation compilation,
        bool isGenerated,
        string projectPath,
        CancellationToken cancellationToken
        )
    {
        var syntaxRoot = syntaxTree.GetRoot(cancellationToken);
        var semanticModel = compilation.GetSemanticModel(syntaxTree);

        var syntaxVisitor = new SyntaxVisitor(
            _logger,
            _filter,
            isGenerated,
            projectPath,
            _graphData,
            semanticModel
            );

        syntaxVisitor.Visit(syntaxRoot);
    }

    private async Task<Compilation> GetCompilation(Project project, CancellationToken cancellationToken)
    {
        var compilation = await project.GetCompilationAsync(cancellationToken)
            ?? throw new Exception($"Fail to get compilation for project {project.Name}");

        HandleErrors(project, compilation);

        return compilation;
    }

    private void HandleErrors(Project project, Compilation compilation)
    {
        var diagErrors = compilation.GetDiagnostics()
            .Where(m => m.Severity == DiagnosticSeverity.Error)
            .ToArray();

        if (diagErrors.Length == 0)
        {
            return;
        }

        foreach (var error in diagErrors)
        {
            _logger.LogError(GetDiagMessage(error));
        }

        var fatalMessage = $"Project {Path.GetFileName(project.FilePath)} has errors, build break";
        _logger.LogCritical(fatalMessage);

        throw new CSharpDepsGraphException(fatalMessage);
    }

    private string GetDiagMessage(Diagnostic diagnostic)
    {
        var span = diagnostic.Location.GetMappedLineSpan();
        var line = span.StartLinePosition.Line + 1;
        var column = span.StartLinePosition.Character + 1;
        var path = span.Path;

        return $"{path}:{line}:{column} {diagnostic.GetMessage(_cultureInfo)}";
    }
}