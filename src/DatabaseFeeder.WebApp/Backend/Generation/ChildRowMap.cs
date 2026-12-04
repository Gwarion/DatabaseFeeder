using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace DatabaseFeeder;

internal sealed class ChildRowMap
{
    private const int CheckpointSize = 1024;
    private readonly long parentCount;
    private readonly int minimum;
    private readonly int maximum;
    private readonly ulong seed;
    private readonly List<long> checkpoints = [];
    private long cachedParent;
    private long cachedStart;
    private long cachedEnd;

    public long RowCount { get; }

    public ChildRowMap(long parentCount, int minimum, int maximum, Guid runId, string entity, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(parentCount);
        ArgumentOutOfRangeException.ThrowIfNegative(minimum);
        if (maximum < minimum) throw new ArgumentOutOfRangeException(nameof(maximum));
        cancellationToken.ThrowIfCancellationRequested();
        _ = checked(parentCount * maximum);
        this.parentCount = parentCount;
        this.minimum = minimum;
        this.maximum = maximum;
        seed = BinaryPrimitives.ReadUInt64LittleEndian(SHA256.HashData(Encoding.UTF8.GetBytes($"{runId:N}:{entity}")));
        if (minimum == maximum)
        {
            RowCount = checked(parentCount * minimum);
            return;
        }
        long total = 0;
        for (long parent = 0; parent < parentCount; parent++)
        {
            if (parent % CheckpointSize == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
                checkpoints.Add(total);
            }
            total = checked(total + GetChildCount(parent));
        }
        RowCount = total;
    }

    public long GetParentRow(long row)
    {
        if (row < 0 || row >= RowCount) throw new ArgumentOutOfRangeException(nameof(row));
        if (minimum == maximum) return row / minimum;
        if (row >= cachedStart && row < cachedEnd) return cachedParent;
        if (row < cachedStart || row - cachedEnd > CheckpointSize)
        {
            var low = 0;
            var high = checkpoints.Count;
            while (low < high)
            {
                var middle = low + (high - low) / 2;
                if (checkpoints[middle] <= row) low = middle + 1;
                else high = middle;
            }
            cachedParent = (long)(low - 1) * CheckpointSize;
            cachedStart = checkpoints[low - 1];
            cachedEnd = cachedStart;
        }
        while (cachedParent < parentCount)
        {
            cachedEnd = cachedStart + GetChildCount(cachedParent);
            if (row < cachedEnd) return cachedParent;
            cachedParent++;
            cachedStart = cachedEnd;
        }
        throw new InvalidOperationException("The child row has no parent.");
    }

    private long GetChildCount(long parent)
    {
        var value = unchecked(seed + (ulong)parent * 0x9E3779B97F4A7C15UL);
        value = unchecked((value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL);
        value = unchecked((value ^ (value >> 27)) * 0x94D049BB133111EBUL);
        value ^= value >> 31;
        return minimum + (long)(value % ((ulong)maximum - (ulong)minimum + 1));
    }
}
