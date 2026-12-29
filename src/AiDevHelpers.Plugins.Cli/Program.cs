using System.Text.Json;
using AiDevHelpers.Plugins.Cli;

const string Usage = "usage: plugins validate <folder|zip|csproj> [--provider <folder|zip|csproj>]... [--json]";

try
{
    // The child process of validate.
    if (args is ["load", var root, var folder, var result, var ide])
    {
        LoadCheck.Run(root, folder, result, ide.Length == 0 ? null : ide);
        return 0;
    }

    if (args is not ["validate", var input, .. var rest])
    {
        Console.Error.WriteLine(Usage);
        return 2;
    }

    var providers = new List<string>();
    var json = false;
    for (var i = 0; i < rest.Length; i++)
    {
        if (rest[i] == "--json")
        {
            json = true;
        }
        else if (rest[i] == "--provider" && i + 1 < rest.Length)
        {
            providers.Add(rest[++i]);
        }
        else
        {
            Console.Error.WriteLine(Usage);
            return 2;
        }
    }

    var report = await Validator.ValidateAsync(input, providers, TimeSpan.FromSeconds(10), CancellationToken.None).ConfigureAwait(false);
    if (json)
    {
        Console.WriteLine(JsonSerializer.Serialize(report, Report.Json));
    }
    else
    {
        foreach (var finding in report.Results)
        {
            Console.WriteLine($"{finding.Severity} {finding.Code}: {finding.Message} ({finding.Help})");
        }

        Console.WriteLine(report.Ok ? "OK" : report.Verified ? "FAILED" : "NOT VERIFIED");
    }

    return report.Ok ? 0 : 1;
}
catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
{
    Console.Error.WriteLine(exception.Message);
    return 2;
}
