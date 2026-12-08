namespace DatabaseFeeder.Configuration;

/// <summary>A generator as configured, before it is matched against the EF model.</summary>
internal sealed record ValueGeneratorRegistration(Type EntityType, string PropertyName, Func<ValueContext, object> Generate);
