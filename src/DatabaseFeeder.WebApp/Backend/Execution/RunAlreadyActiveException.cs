namespace DatabaseFeeder;

internal sealed class RunAlreadyActiveException() : InvalidOperationException("A run is already active. Wait for it to finish or cancel it.");
