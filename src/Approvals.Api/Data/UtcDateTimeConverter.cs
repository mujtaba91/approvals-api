using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Approvals.Api.Data;

// datetime2 does not store the kind, so mark values as UTC when reading.
public class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
    value => value,
    value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
