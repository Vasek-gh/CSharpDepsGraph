using CSharpDepsGraph.Transforming;
using CSharpDepsGraph.Cli.Options;

namespace CSharpDepsGraph.Cli.Commands;

public static class CommandsUtils
{
    public static Stream CreateOutputStream(string inputFileName, string? outputFileName, string defaultExtension)
    {
        var fullPath = Path.GetFullPath(outputFileName ?? GetDefaultOutputFileName(inputFileName, defaultExtension));
        var fullDirectory = Path.GetDirectoryName(fullPath);
        if (fullDirectory is not null && !Directory.Exists(fullDirectory))
        {
            Directory.CreateDirectory(fullDirectory);
        }

        return new FileStream(fullPath, FileMode.Create);
    }

    private static string GetDefaultOutputFileName(string inputFileName, string defaultExtension)
    {
        return $"{Path.GetFileNameWithoutExtension(inputFileName)}.{defaultExtension}";
    }

    public static ITransformer GetFlatExportTransformer(ExportOptions settings)
    {
        return new TransformerBuilder()
            .WithMetaDataHide(settings.HideExternal)
            .WithExportLevel(settings.ExportLevel, true)
            .WithSymbolFilters(settings.NodeFilters)
            .Build();
    }

    public static ITransformer GetHierarchyExportTransformer(ExportOptions settings)
    {
        return new TransformerBuilder()
            .WithMetaDataHide(settings.HideExternal)
            .WithExportLevel(settings.ExportLevel, false)
            .WithSymbolFilters(settings.NodeFilters)
            .Build();
    }
}