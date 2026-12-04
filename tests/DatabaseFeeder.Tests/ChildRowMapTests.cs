namespace DatabaseFeeder.Tests;

public sealed class ChildRowMapTests
{
    [Theory]
    [InlineData(0, 1)]
    [InlineData(0, 5)]
    [InlineData(2, 7)]
    [InlineData(3, 3)]
    public void RandomAndReverseLookupsPreserveSequentialParentAssignments(int minimum, int maximum)
    {
        const int parentCount = 4097;
        var map = new ChildRowMap(parentCount, minimum, maximum,
            Guid.Parse("e9fe5135-51f4-4a0f-8aa2-59e638393f78"), "child");
        var expected = Enumerable.Range(0, checked((int)map.RowCount)).Select(row => map.GetParentRow(row)).ToArray();
        Assert.Equal(expected.Order(), expected);
        var counts = expected.GroupBy(parent => parent).ToDictionary(group => group.Key, group => group.Count());
        for (var parent = 0; parent < parentCount; parent++)
            Assert.InRange(counts.GetValueOrDefault(parent), minimum, maximum);

        for (var row = expected.Length - 1; row >= 0; row--)
            Assert.Equal(expected[row], map.GetParentRow(row));

        var rows = Enumerable.Range(0, expected.Length).ToArray();
        new Random(42).Shuffle(rows);
        foreach (var row in rows)
            Assert.Equal(expected[row], map.GetParentRow(row));

        Assert.Throws<ArgumentOutOfRangeException>(() => map.GetParentRow(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => map.GetParentRow(map.RowCount));
    }

    [Theory]
    [InlineData(0, 0, 5)]
    [InlineData(100, 0, 0)]
    public void EmptyMappingHasNoValidParentLookups(long parentCount, int minimum, int maximum)
    {
        var map = new ChildRowMap(parentCount, minimum, maximum, Guid.NewGuid(), "child");
        Assert.Equal(0, map.RowCount);
        Assert.Throws<ArgumentOutOfRangeException>(() => map.GetParentRow(0));
    }
}
