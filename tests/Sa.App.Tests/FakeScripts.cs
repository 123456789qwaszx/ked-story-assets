using Sa.Core;

namespace Sa.App.Tests;

/// <summary>
/// 가짜 <c>st</c> — 정해 둔 답을 낸다. 진짜 <c>st</c>와 이 PC의 자리 파일을 쓰지 않는다.
/// <see cref="Hold"/>면 <see cref="Release"/>까지 답하지 않는다 — "맞대는 중"을 본다.
/// </summary>
internal sealed class FakeScripts(ScriptMatch answer) : IScriptQuery
{
    private readonly ManualResetEventSlim _gate = new(initialState: true);

    /// <summary>맞대지 못한다 — st가 없는 PC.</summary>
    public static FakeScripts None => new(ScriptMatch.Failed("st의 자리가 없다 — 런처에서 Story Tools를 받는다"));

    public static FakeScripts Uses(params ScriptUse[] uses) => new(ScriptMatch.Of(uses, []));

    /// <summary>답을 바꾼다 — 다음에 물을 때부터.</summary>
    public ScriptMatch Answer { get; set; } = answer;

    /// <summary>물은 수.</summary>
    public int Asked { get; private set; }

    public FakeScripts Hold()
    {
        _gate.Reset();
        return this;
    }

    public void Release() => _gate.Set();

    public ScriptMatch Ask(string project)
    {
        Asked++;
        _gate.Wait(TimeSpan.FromSeconds(30));
        return Answer;
    }
}
