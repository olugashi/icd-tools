using Icd.Core;
using Icd.Host.Tools;

namespace Icd.Integration.Tests;

/// <summary>Uses <c>buf</c>, and lets a test change its answers.</summary>
internal sealed class CompilerDouble : IProtoCompiler
{
    private int _count;
    private int _running;

    /// <summary>Gets the number of the compilation, starting with 1, and its result.</summary>
    public Func<int, CompileResult, CompileResult> AfterCompile { get; set; } = (_, result) => result;

    public IReadOnlyList<Issue> Breaking { get; init; } = [];

    /// <summary>The largest number of compilations at the same time.</summary>
    public int MostRunning { get; private set; }

    public Task<string?> VersionAsync(CancellationToken cancellationToken) => TestProject.Buf.VersionAsync(cancellationToken);

    public async Task<CompileResult> CompileAsync(IReadOnlyDictionary<string, byte[]> files, CancellationToken cancellationToken)
    {
        MostRunning = Math.Max(MostRunning, Interlocked.Increment(ref _running));
        var result = await TestProject.Buf.CompileAsync(files, cancellationToken);
        Interlocked.Decrement(ref _running);
        return AfterCompile(++_count, result);
    }

    public Task<IReadOnlyList<Issue>> FindBreakingAsync(
        IReadOnlyDictionary<string, byte[]> files, byte[] baseline, CancellationToken cancellationToken) => Task.FromResult(Breaking);
}
