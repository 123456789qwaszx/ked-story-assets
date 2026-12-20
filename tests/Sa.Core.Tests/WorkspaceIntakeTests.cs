namespace Sa.Core.Tests;

public sealed class WorkspaceIntakeTests
{
    [Theory]
    [InlineData("lock")]
    [InlineData("truncated")]
    [InlineData("changed")]
    [InlineData("input")]
    public void RefusesUnsafeReplacement(string failure)
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        string old = FakeProject.AddPicture(project,"backgrounds","field",200,100);
        string source = Path.Combine(bench.Work,"field.png");
        byte[] png = FakePng.Make(320,200);
        File.WriteAllBytes(source,failure == "truncated" ? png[..24] : png);
        var target = IntakeTarget.Pictures(AssetLibrary.Read(project),IntakeKind.Background);
        var plan = AssetIntake.Plan(target,[source]).WithReplace(0,true);
        if (failure == "changed") File.WriteAllBytes(old,FakePng.Make(450,300));
        if (failure == "input") File.WriteAllText(source,"invalid");
        byte[] before = File.ReadAllBytes(old);
        var bin = new FakeBin(bench.Work);
        using (var guard = failure == "lock" ? File.Open(old,FileMode.Open,FileAccess.ReadWrite,FileShare.None) : null)
            Assert.Single(AssetIntake.Apply(plan,bin.AsOutside()).Failed);
        Assert.Empty(bin.Trashed);
        Assert.Equal(before,File.ReadAllBytes(old));
        Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(old)!,"*.tmp"));
    }
}
