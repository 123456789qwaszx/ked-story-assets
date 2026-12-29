using System.Reflection;
using Sa.Core;

namespace Sa.App.Tests;

// Optional cross-repository fixtures use the same in-process command library as
// Launcher. The hosted panel gets its real IScriptQuery directly from Workbench.
internal sealed class LibraryQuery : IScriptQuery
{
    private readonly Func<string[],TextWriter,TextWriter,int> _run;
    public bool Unavailable { get; set; }

    public LibraryQuery(string repos)
    {
        string path = Path.Combine(repos,"ked-launcher","lib","R03","st.dll");
        _run = Assembly.LoadFrom(path).GetType("St.Cli.StCli",true)!.GetMethod("Run")!
            .CreateDelegate<Func<string[],TextWriter,TextWriter,int>>();
    }

    public ScriptMatch Ask(string project)
    {
        if (Unavailable) return ScriptMatch.Failed("대본을 읽을 수 없습니다.");
        using var output = new StringWriter();
        using var error = new StringWriter();
        int status = _run(["assets",project,"--json"],output,error);
        return StAssetsOutput.Read(status,output.ToString(),error.ToString(),project);
    }

    public string Run(string command, string folder)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        int status = _run([command,folder,"--json"],output,error);
        Assert.True(status == 0,error.ToString()+output);
        return output.ToString();
    }
}
