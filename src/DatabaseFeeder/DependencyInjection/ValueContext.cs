namespace DatabaseFeeder.DependencyInjection;

/// <summary>What a custom value generator knows about the row being generated</summary>
/// <param name="Row">Index of the row in its table for this run, from 0</param>
/// <param name="RowCount">Number of rows generated for the table in this run</param>
public readonly record struct ValueContext(int Row, int RowCount);
