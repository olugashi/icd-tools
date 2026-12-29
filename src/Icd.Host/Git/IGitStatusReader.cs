namespace Icd.Host.Git;

/// <summary>Reads the local Git state of a folder. Tests replace it to reach states that are slow to create with Git.</summary>
public interface IGitStatusReader
{
    Task<GitStatus> ReadAsync(string directory, CancellationToken cancellationToken = default);
}
