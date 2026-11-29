using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace BlogApi.Data;

// SQLite зберігає DateTime як текст без часового поясу, тому EF Core читає його з Kind = Unspecified,
// і в JSON такі дати йдуть без "Z". Усі дати в базі — UTC, тож при читанні позначаємо їх як Utc.
public class UtcDateTimeConverter : ValueConverter<DateTime, DateTime>
{
    public UtcDateTimeConverter()
        : base(
            // Запис: локальний час переводимо в UTC, Unspecified вважаємо вже UTC
            v => v.Kind == DateTimeKind.Local ? v.ToUniversalTime() : v,
            // Читання: значення з бази — завжди UTC
            v => DateTime.SpecifyKind(v, DateTimeKind.Utc))
    {
    }
}
