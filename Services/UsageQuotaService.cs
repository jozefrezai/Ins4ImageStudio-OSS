using System.Data;
using Ins4ImageStudio.Data;
using Ins4ImageStudio.Models;
using Microsoft.EntityFrameworkCore;

namespace Ins4ImageStudio.Services;

public sealed class UsageQuotaExceededException(string message) : Exception(message);

public interface IUsageQuotaLease : IAsyncDisposable
{
    Task CompleteAsync(int? usedUnits = null, CancellationToken cancellationToken = default);
}

public interface IUsageQuotaService
{
    Task<IUsageQuotaLease> ReserveAsync(string userId, string operation, int units, CancellationToken cancellationToken);
}

public sealed class UsageQuotaService(ImageStudioDbContext db, ICurrentUser currentUser) : IUsageQuotaService
{
    public async Task<IUsageQuotaLease> ReserveAsync(string userId, string operation, int units, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(currentUser.UserId) || !string.Equals(currentUser.UserId, userId, StringComparison.Ordinal))
            throw new UnauthorizedAccessException("Usage must be reserved for the signed-in user.");
        if (units is < 1 or > 60) throw new ArgumentOutOfRangeException(nameof(units));
        operation = operation switch
        {
            "prompt" or "image" or "video" or "caption" => operation,
            _ => throw new ArgumentOutOfRangeException(nameof(operation))
        };

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var user = await db.Users.FromSqlInterpolated(
            $"SELECT * FROM dbo.AspNetUsers WITH (UPDLOCK, HOLDLOCK) WHERE Id = {userId}")
            .SingleOrDefaultAsync(cancellationToken);
        if (user is null || !user.IsActive) throw new UnauthorizedAccessException("The account is unavailable.");

        var settings = await db.RuntimeAiSettings.FromSqlRaw(
            "SELECT TOP (1) * FROM dbo.RuntimeAiSettings WITH (UPDLOCK, HOLDLOCK) ORDER BY Id")
            .AsNoTracking().FirstOrDefaultAsync(cancellationToken);
        var dailyLimit = operation switch
        {
            "prompt" => settings?.DailyPromptLimitPerUser ?? 30,
            "image" => settings?.DailyImageLimitPerUser ?? 20,
            "video" => settings?.DailyVideoLimitPerUser ?? 5,
            _ => settings?.DailyCaptionLimitPerUser ?? 30
        };
        var maxConcurrent = settings?.MaxConcurrentOperationsPerUser ?? 2;
        var globalConcurrent = settings?.MaxConcurrentOperationsGlobal ?? 8;
        var now = DateTime.UtcNow;
        await db.UserUsageReservations.IgnoreQueryFilters()
            .Where(x => x.Status == "Reserved" && x.LeaseExpiresAtUtc <= now)
            .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.Status, "Expired"), cancellationToken);

        var day = DateOnly.FromDateTime(now);
        var reservedOrUsed = await db.UserUsageReservations.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.UserId == userId && x.UsageDateUtc == day && x.Operation == operation
                && (x.Status == "Reserved" || x.Status == "Completed"))
            .SumAsync(x => (int?)x.Units, cancellationToken) ?? 0;
        if (reservedOrUsed + units > dailyLimit)
            throw new UsageQuotaExceededException($"Daily {operation} quota reached. Try again after the UTC day resets or contact an administrator.");

        var userInFlight = await db.UserUsageReservations.IgnoreQueryFilters().AsNoTracking()
            .CountAsync(x => x.UserId == userId && x.Status == "Reserved" && x.LeaseExpiresAtUtc > now, cancellationToken);
        if (userInFlight >= maxConcurrent)
            throw new UsageQuotaExceededException("You already have the maximum number of active generation operations.");
        var globalInFlight = await db.UserUsageReservations.IgnoreQueryFilters().AsNoTracking()
            .CountAsync(x => x.Status == "Reserved" && x.LeaseExpiresAtUtc > now, cancellationToken);
        if (globalInFlight >= globalConcurrent)
            throw new UsageQuotaExceededException("The application is at its configured generation capacity. Try again shortly.");

        var reservation = new UserUsageReservation
        {
            UserId = userId,
            Operation = operation,
            Units = units,
            UsageDateUtc = day,
            ReservedAtUtc = now,
            LeaseExpiresAtUtc = now.AddMinutes(30),
            Status = "Reserved"
        };
        db.UserUsageReservations.Add(reservation);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new Lease(db, reservation.Id);
    }

    private sealed class Lease(ImageStudioDbContext db, Guid id) : IUsageQuotaLease
    {
        private bool _completed;

        public async Task CompleteAsync(int? usedUnits = null, CancellationToken cancellationToken = default)
        {
            var row = await db.UserUsageReservations.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
            if (row is null || row.Status != "Reserved") return;
            if (usedUnits is < 0 || usedUnits > row.Units)
                throw new ArgumentOutOfRangeException(nameof(usedUnits));
            row.Units = usedUnits ?? row.Units;
            row.Status = row.Units == 0 ? "Released" : "Completed";
            row.CompletedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
            _completed = true;
        }

        public async ValueTask DisposeAsync()
        {
            if (_completed) return;
            var row = await db.UserUsageReservations.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.Id == id);
            if (row is null || row.Status != "Reserved") return;
            row.Status = "Released";
            row.CompletedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync();
        }
    }
}
