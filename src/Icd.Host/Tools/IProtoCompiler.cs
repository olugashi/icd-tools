using Icd.Core;

namespace Icd.Host.Tools;

/// <summary>The result of compiling modules: a descriptor set, or the errors.</summary>
public sealed record CompileResult(byte[]? Image, IReadOnlyList<Issue> Errors);

/// <summary>
/// The external compiler. Tests replace it to show what the tool does when the compiler
/// loses content, is slow, or finds a problem that the tool itself does not see.
/// </summary>
public interface IProtoCompiler
{
    /// <summary>The version of the compiler, or null if it cannot run.</summary>
    Task<string?> VersionAsync(CancellationToken cancellationToken);

    /// <summary>Compiles all modules together.</summary>
    /// <param name="files">File content by path, such as <c>proto/common/v1/common.proto</c>.</param>
    Task<CompileResult> CompileAsync(IReadOnlyDictionary<string, byte[]> files, CancellationToken cancellationToken);

    /// <summary>Lists the changes since a published descriptor set that the compiler considers breaking.</summary>
    Task<IReadOnlyList<Issue>> FindBreakingAsync(
        IReadOnlyDictionary<string, byte[]> files, byte[] baseline, CancellationToken cancellationToken);
}
