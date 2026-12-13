using Microsoft.Build.Locator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.MSBuild;
using Microsoft.Extensions.Logging;
using CSharpDepsGraph.Building;
using CSharpDepsGraph.Cli.Options;
using CSharpDepsGraph.Tools;

namespace CSharpDepsGraph.Cli.Commands;

public sealed class BuildCommand : IRootCommand
{
    private readonly ILogger _logger;
    private readonly ILoggerFactory _loggerFactory;
    private readonly IGraphCommand _command;
    private readonly BuildingOptions _options;

    public BuildCommand(
        ILoggerFactory loggerFactory,
        BuildingOptions options,
        IGraphCommand command
        )
    {
        _loggerFactory = loggerFactory;
        _options = options.Validate();
        _command = command;

        _logger = loggerFactory.CreateLogger<BuildCommand>();
    }

    public Task Execute(CancellationToken cancellationToken)
    {
        return DoExecute(cancellationToken);
    }

    private async Task DoExecute(CancellationToken cancellationToken)
    {
        using var loggerScope = _logger.BeginProcessScope();

        MSBuildLocator.RegisterDefaults();

        using var workspace = CreateWorkspace();

        var projects = await OpenProjects(workspace, cancellationToken);
        var graph = await CreateGraph(projects, cancellationToken);

        var ctx = new GraphContext()
        {
            Graph = graph,
            InputFile = _options.FileName,
        };

        await _command.Execute(ctx, cancellationToken);
    }

    private MSBuildWorkspace CreateWorkspace()
    {
        var props = CreateProps();
        var workspace = MSBuildWorkspace.Create(props);
        workspace.LoadMetadataForReferencedProjects = false;

        return workspace;
    }

    private Task<IGraph> CreateGraph(
        IEnumerable<Project> projects,
        CancellationToken cancellationToken
        )
    {
        var builder = new GraphBuilder(_loggerFactory, _options.GraphOptions);
        return builder.Run(projects, cancellationToken);
    }

    private async Task<IEnumerable<Project>> OpenProjects(
        MSBuildWorkspace workspace,
        CancellationToken cancellationToken
        )
    {
        var filePath = _options.FileName;
        var fileExtension = Path.GetExtension(filePath);
        var projects = fileExtension switch
        {
            ".sln" or ".slnx" => await OpenSolution(workspace, cancellationToken),
            ".csproj" => await OpenProject(workspace, cancellationToken),
            _ => throw new Exception($"Unsupported extension: {fileExtension}")
        };

        return projects;
    }

    private async Task<IEnumerable<Project>> OpenSolution(
        MSBuildWorkspace workspace,
        CancellationToken cancellationToken
        )
    {
        _logger.LogInformation("Open solution...");

        var progress = new Progress(_logger);
        var solution = await workspace.OpenSolutionAsync(
            solutionFilePath: _options.FileName,
            progress: progress,
            cancellationToken: cancellationToken
            );

        var newSolution = solution;
        foreach (var projectId in solution.ProjectIds)
        {
            var project = solution.GetProject(projectId);
            if (project?.ParseOptions is null)
            {
                continue;
            }

            newSolution = newSolution.WithProjectParseOptions(
                projectId,
                project.ParseOptions.WithDocumentationMode(DocumentationMode.None)
                );
        }

        return newSolution.Projects;
    }

    private static Task<IEnumerable<Microsoft.CodeAnalysis.Project>> OpenProject(
        MSBuildWorkspace workspace,
        CancellationToken cancellationToken
        )
    {
        throw new Exception($"Unsupported extension: csproj");
        /* todo
        _logger.LogInformation("Open project...");

        var project = await workspace.OpenProjectAsync(
            _options.FileName,
            cancellationToken: cancellationToken
            );

        return new[] { project };
        */
    }

    private Dictionary<string, string> CreateProps()
    {
        var result = new Dictionary<string, string>();

        foreach (var prop in _options.Properties ?? [])
        {
            result.Add(prop.Key, prop.Value);
        }

        result.Add("AnalysisMode", "none");
        result.Add("GenerateDocumentationFile", "false");
        result.Add("EmitCompilerGeneratedFiles", "false");
        result.Add("BuildingInsideVisualStudio", "false");
        result.Add("DesignTimeBuild", "false");
        result.Add("SkipCompilerExecution", "true");

        // todo:
        // <Project>
        //   <ItemGroup>
        //     <CompilerVisibleProperty Include="BaseIntermediateOutputPath" />
        //     <CompilerVisibleProperty Include="EmitCompilerGeneratedFiles" />
        //     <CompilerVisibleProperty Include="CompilerGeneratedFilesOutputPath" />
        //     <CompilerVisibleProperty Include="MSBuildProjectDirectory" />
        //   </ItemGroup>
        // </Project>
        // We can make properties visible to Roslyn using CustomBeforeMicrosoftCommonTargets
        // result.Add("CustomBeforeMicrosoftCommonTargets", "inject.props");

        return result;
    }

    private class Progress : IProgress<ProjectLoadProgress>
    {
        private readonly ILogger _logger;

        public Progress(ILogger logger)
        {
            _logger = logger;
        }

        public void Report(ProjectLoadProgress value)
        {
            _logger.LogProjectLoadProgress(value.Operation, value.FilePath);
        }
    }
}