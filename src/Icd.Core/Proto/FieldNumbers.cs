namespace Icd.Core.Proto;

/// <summary>The field numbers that Protocol Buffers allows.</summary>
internal static class FieldNumbers
{
    public const int Max = 536870911;

    private const int FirstReserved = 19000;
    private const int LastReserved = 19999;

    public static bool IsAllowed(int number) => number is >= 1 and <= Max and not (>= FirstReserved and <= LastReserved);

    /// <summary>Returns the number, or the first one after the range that Protocol Buffers keeps for itself.</summary>
    public static int SkipReserved(int number) => number is >= FirstReserved and <= LastReserved ? LastReserved + 1 : number;
}
