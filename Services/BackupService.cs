using System.Globalization;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SariSariStore.Data;

namespace SariSariStore.Services;

public record BackupInfo(string FileName, DateTime CreatedAt, long SizeBytes);

/// <summary>
/// Keeps automatic copies of the SQLite file in App_Data/backups: one per day,
/// latest 14 kept. A backup can be restored while the app is running, and the
/// current data is copied first so a restore can be undone.
/// </summary>
public class BackupService(AppDbContext db, IWebHostEnvironment env, StoreClock clock)
{
    public const int KeepCopies = 14;
    private const string Prefix = "sari-sari-backup-";
    private const string StampFormat = "yyyy-MM-dd-HHmmss";

    public string BackupFolder => Path.Combine(env.ContentRootPath, "App_Data", "backups");

    private string? DatabaseFilePath
    {
        get
        {
            var source = db.Database.GetDbConnection().DataSource;
            return string.IsNullOrWhiteSpace(source)
                ? null
                : Path.GetFullPath(Path.Combine(env.ContentRootPath, source));
        }
    }

    /// <summary>Make today's backup if it does not exist yet.</summary>
    public async Task<string?> EnsureDailyBackupAsync()
    {
        Directory.CreateDirectory(BackupFolder);
        var todayPrefix = $"{Prefix}{clock.Today:yyyy-MM-dd}-";
        if (Directory.EnumerateFiles(BackupFolder, todayPrefix + "*.db").Any())
        {
            return null;
        }

        var path = await CreateSnapshotAsync();
        return path;
    }

    public List<BackupInfo> ListBackups()
    {
        if (!Directory.Exists(BackupFolder))
        {
            return new();
        }

        return new DirectoryInfo(BackupFolder)
            .GetFiles(Prefix + "*.db")
            .OrderByDescending(f => f.Name, StringComparer.OrdinalIgnoreCase)
            .Select(f => new BackupInfo(f.Name, ParseCreatedAt(f), f.Length))
            .ToList();
    }

    /// <summary>Returns null on success, or a plain error message.</summary>
    public async Task<string?> RestoreAsync(string? fileName)
    {
        var match = ListBackups().FirstOrDefault(b => b.FileName == fileName);
        if (match is null)
        {
            return "Choose a backup from the list.";
        }

        var live = db.Database.GetConnectionString();
        if (string.IsNullOrWhiteSpace(live))
        {
            return "Database connection was not found.";
        }

        // Work from a private copy so pruning old backups cannot touch the source file.
        var temp = Path.Combine(Path.GetTempPath(), $"sari-restore-{Guid.NewGuid():N}.db");
        File.Copy(Path.Combine(BackupFolder, match.FileName), temp);

        try
        {
            // Save the current data first, so the restore can be undone.
            try
            {
                await CreateSnapshotAsync();
            }
            catch
            {
                return "Could not save a safety copy first. Nothing was restored.";
            }

            SqliteConnection.ClearAllPools();
            try
            {
                using var source = new SqliteConnection($"Data Source={temp};Mode=ReadOnly");
                source.Open();
                using var destination = new SqliteConnection(live);
                destination.Open();
                source.BackupDatabase(destination);
            }
            catch (Exception ex) when (ex is SqliteException or IOException)
            {
                return "The backup could not be restored. Nothing was changed.";
            }
            finally
            {
                SqliteConnection.ClearAllPools();
            }

            return null;
        }
        finally
        {
            try
            {
                if (File.Exists(temp))
                {
                    File.Delete(temp);
                }
            }
            catch (IOException)
            {
                // A leftover temp file is harmless.
            }
        }
    }

    private async Task<string> CreateSnapshotAsync()
    {
        Directory.CreateDirectory(BackupFolder);
        var target = NextBackupPath();
        var source = DatabaseFilePath;

        try
        {
            // VACUUM INTO writes a clean snapshot even while the app is running.
            // The path is built here (never from user input) and single quotes are escaped.
            var vacuumSql = $"VACUUM INTO '{target.Replace("'", "''")}'";
            await db.Database.ExecuteSqlRawAsync(vacuumSql);
        }
        catch
        {
            if (string.IsNullOrEmpty(source) || !File.Exists(source))
            {
                throw;
            }

            File.Copy(source, target, overwrite: false);
        }

        PruneOldBackups();
        return target;
    }

    private string NextBackupPath()
    {
        var stamp = clock.Now.ToString(StampFormat, CultureInfo.InvariantCulture);
        var path = Path.Combine(BackupFolder, $"{Prefix}{stamp}.db");
        for (var attempt = 2; File.Exists(path) && attempt < 100; attempt++)
        {
            path = Path.Combine(BackupFolder, $"{Prefix}{stamp}-{attempt}.db");
        }

        return path;
    }

    private void PruneOldBackups()
    {
        var old = new DirectoryInfo(BackupFolder)
            .GetFiles(Prefix + "*.db")
            .OrderByDescending(f => f.Name, StringComparer.OrdinalIgnoreCase)
            .Skip(KeepCopies);

        foreach (var file in old)
        {
            try
            {
                file.Delete();
            }
            catch (IOException)
            {
                // Leave it for the next run if the file is busy.
            }
        }
    }

    private static DateTime ParseCreatedAt(FileInfo file)
    {
        var stem = file.Name[Prefix.Length..];
        if (stem.EndsWith(".db", StringComparison.OrdinalIgnoreCase))
        {
            stem = stem[..^3];
        }

        var stamp = stem.Length >= StampFormat.Length ? stem[..StampFormat.Length] : stem;
        return DateTime.TryParseExact(stamp, StampFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var created)
            ? created
            : file.LastWriteTime;
    }
}
