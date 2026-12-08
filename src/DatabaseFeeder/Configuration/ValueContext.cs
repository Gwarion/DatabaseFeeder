namespace DatabaseFeeder.Configuration;

/// <summary>What a custom value generator knows about the row being generated.</summary>
/// <param name="Row">Index of the row in its table for this run, from 0. Handy for unique values.</param>
/// <param name="RowCount">Number of rows generated for the table in this run.</param>
/// <param name="Random">The feeder's random source.</param>
/// <param name="Services">The host app's services, for generators that need something registered there.</param>
public readonly record struct ValueContext(int Row, int RowCount, Random Random, IServiceProvider Services);
