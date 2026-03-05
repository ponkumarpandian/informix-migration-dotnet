using InformixMigration.Core.Interfaces;
using InformixMigration.Core.Interfaces.Repositories;
using InformixMigration.Infrastructure.Data;
using InformixMigration.Infrastructure.Messaging;
using InformixMigration.Infrastructure.Repositories;
using IBM.EntityFrameworkCore;
using IBM.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace InformixMigration.Infrastructure;

public static class DependencyInjection
{
    /// <summary>
    /// Registers all Infrastructure services:
    ///  - EF Core DbContext with IBM Informix ADO.NET connection
    ///  - Repository implementations
    ///  - Unit of Work
    ///  - GCP PubSub publisher
    /// Called from Api/Program.cs as: builder.Services.AddInfrastructure(config)
    /// </summary>
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // EF Core — uses IBM.Data.DB2.Core as the ADO.NET provider.
        // Connection string is read from INFORMIX_CONN env var (injected by Cloud Run / Secret Manager).
        var connStr = configuration["INFORMIX_CONN"]
                      ?? throw new InvalidOperationException("INFORMIX_CONN env var is not set.");

        // IBM.EntityFrameworkCore — IBM's official EF Core provider.
        // Despite the method being named UseDb2(), it correctly handles Informix
        // connection strings. IBM's driver auto-detects the Informix engine when
        // the connection string contains SERVER= or INFORMIXSERVER= instead of
        // a DB2 DSN.
        //
        // Informix connection string format:
        //   "Server=myhost:9088;Database=mydb;UID=informix;PWD=secret;"
        // OR (using ODBC-style DSN from CSDK sqlhosts file):
        //   "Dsn=myinformix;UID=informix;PWD=secret;"
        services.AddDbContext<InformixDbContext>(options =>
            options.UseDb2(connStr, p => p.SetServerInfo(IBMDBServerType.IDS)));


        // Repositories — registered scoped to match DbContext lifetime
        services.AddScoped<ICustomerRepository, CustomerRepository>();
        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<IReportRepository, ReportRepository>();
        services.AddScoped<ICategoryRepository, CategoryRepository>();

        // Unit of Work — scoped; each HTTP request gets one scope
        services.AddScoped<IUnitOfWork, UnitOfWork>();

        // GCP Pub/Sub publisher — singleton; PublisherClient internal gRPC channels are thread-safe
        var pubsubProjectId = configuration["PUBSUB_PROJECT_ID"]
                              ?? throw new InvalidOperationException("PUBSUB_PROJECT_ID env var is not set.");
        services.AddSingleton<IGcpEventPublisher>(
            new GcpPubSubPublisher(pubsubProjectId));

        return services;
    }
}
