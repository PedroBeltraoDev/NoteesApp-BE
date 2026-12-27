using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace NotesApp.Api.Data;

// datetime2 (SQL Server) e TIMESTAMP (Oracle) não guardam o fuso: sem isto a data voltaria sem Kind
// e o JSON sairia sem o "Z"
internal sealed class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
    value => value,
    value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
