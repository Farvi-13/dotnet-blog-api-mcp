using BlogApi.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace BlogApi.Tests;

public class BlogApiFactory : WebApplicationFactory<Program>
{
    private readonly SqliteConnection _connection;

    public BlogApiFactory()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Jwt:Key", "test-signing-key-for-integration-tests-only-1234567890");
        
        builder.ConfigureServices(services =>
        {
            // 1. Прибираємо налаштування справжньої бази з Program.cs
            services.RemoveAll<IDbContextOptionsConfiguration<BlogDbContext>>();

            // 2. Реєструємо DbContext із базою в пам'яті
            services.AddDbContext<BlogDbContext>(options =>
                options.UseSqlite(_connection));
        });
    }

    public void EnsureDatabaseCreated()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BlogDbContext>();
        db.Database.EnsureCreated();
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
            _connection.Dispose();
    }
}