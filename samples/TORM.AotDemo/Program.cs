using TORM;
using DatabaseType = TORM.DatabaseType;

namespace TORM.AotDemo;

public enum UserStatus
{
    Active = 0,
    Inactive = 1,
    Deleted = 2
}

[OrmTable(TableName = "users")]
public class User
{
    [OrmColumn(IsPrimaryKey = true, IsIdentity = true)]
    public long Id { get; set; }

    [OrmColumn(ColumnName = "user_name")]
    public string? Name { get; set; }

    public int Age { get; set; }

    public double Score { get; set; }

    public bool IsActive { get; set; }

    public DateTime CreateTime { get; set; }

    public int? NullableAge { get; set; }

    public UserStatus Status { get; set; }
}

public class UserNameProjection
{
    public long Id { get; set; }
    public string? Name { get; set; }
}

public class Program
{
    public static async Task Main(string[] args)
    {
        Console.WriteLine("=== TORM AOT Demo ===");
        Console.WriteLine($"Runtime: {System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription}");
        Console.WriteLine($"OS: {System.Runtime.InteropServices.RuntimeInformation.OSDescription}");
        Console.WriteLine();

        var dbPath = Path.Combine(Path.GetTempPath(), $"aot_demo_{Guid.NewGuid():N}.db");

        try
        {
            using var db = new OrmClient(new ConnectionConfig
            {
                DatabaseType = DatabaseType.Sqlite,
                ConnectionString = $"Data Source={dbPath};"
            });

            Console.WriteLine("[1] CodeFirst - Creating table...");
            await db.CodeFirst.InitTableAsync<User>().ConfigureAwait(false);
            Console.WriteLine("    Table 'users' created successfully.");

            Console.WriteLine();
            Console.WriteLine("[2] Insert - Inserting test data...");
            var users = new List<User>
            {
                new() { Name = "Alice", Age = 25, Score = 90.5, IsActive = true, CreateTime = DateTime.UtcNow, Status = UserStatus.Active },
                new() { Name = "Bob", Age = 30, Score = 80.0, IsActive = false, CreateTime = DateTime.UtcNow.AddDays(-1), Status = UserStatus.Inactive },
                new() { Name = "Charlie", Age = 35, Score = 70.0, IsActive = true, CreateTime = DateTime.UtcNow.AddDays(-2), Status = UserStatus.Active },
            };

            await db.InsertableRange(users).ExecuteAsync().ConfigureAwait(false);
            Console.WriteLine($"    Inserted {users.Count} users.");

            Console.WriteLine();
            Console.WriteLine("[3] Query - Selecting all users...");
            var allUsers = await db.Queryable<User>().ToListAsync().ConfigureAwait(false);
            Console.WriteLine($"    Found {allUsers.Count} users:");
            foreach (var u in allUsers)
            {
                Console.WriteLine($"    - Id:{u.Id}, Name:{u.Name}, Age:{u.Age}, Score:{u.Score}, Active:{u.IsActive}");
            }

            Console.WriteLine();
            Console.WriteLine("[4] Query with Where - Active users...");
            var activeUsers = await db.Queryable<User>()
                .Where(u => u.IsActive)
                .ToListAsync().ConfigureAwait(false);
            Console.WriteLine($"    Found {activeUsers.Count} active users.");

            Console.WriteLine();
            Console.WriteLine("[5] Query with OrderBy - Top scorer...");
            var topScorer = await db.Queryable<User>()
                .OrderByDescending(u => u.Score)
                .FirstAsync().ConfigureAwait(false);
            Console.WriteLine($"    Top scorer: {topScorer?.Name} with score {topScorer?.Score}");

            Console.WriteLine();
            Console.WriteLine("[6] Update - Updating user...");
            var userToUpdate = allUsers[0];
            userToUpdate.Age = 26;
            userToUpdate.Score = 95.0;
            await db.Updatable(userToUpdate).ExecuteAsync().ConfigureAwait(false);
            Console.WriteLine($"    Updated user: {userToUpdate.Name}");

            Console.WriteLine();
            Console.WriteLine("[7] Query with Projection (named type for AOT)...");
            var userNames = await db.Queryable<User>()
                .Select(u => new UserNameProjection { Id = u.Id, Name = u.Name })
                .ToListAsync().ConfigureAwait(false);
            Console.WriteLine("    User names:");
            foreach (var un in userNames)
            {
                Console.WriteLine($"    - Id:{un.Id}, Name:{un.Name}");
            }

            Console.WriteLine();
            Console.WriteLine("[8] Aggregate - Count, Sum, Avg...");
            var count = await db.Queryable<User>().CountAsync().ConfigureAwait(false);
            var sumAge = await db.Queryable<User>()
                .Select(u => u.Age)
                .Sum<int>()
                .FirstAsync().ConfigureAwait(false);
            var avgScore = await db.Queryable<User>()
                .Select(u => u.Score)
                .Avg<double>()
                .FirstAsync().ConfigureAwait(false);
            Console.WriteLine($"    Count: {count}, Sum(Age): {sumAge}, Avg(Score): {avgScore:F2}");

            Console.WriteLine();
            Console.WriteLine("[9] Delete - Deleting a user...");
            var userToDelete = allUsers[^1];
            await db.Deletable(userToDelete).ExecuteAsync().ConfigureAwait(false);
            Console.WriteLine($"    Deleted user: {userToDelete.Name}");

            Console.WriteLine();
            Console.WriteLine("[10] Saveable - Insert or Update...");
            var saveUser = new User { Id = 100, Name = "SavedUser", Age = 40, Score = 85.0, IsActive = true, CreateTime = DateTime.UtcNow, Status = UserStatus.Active };
            await db.Savable(saveUser).ExecuteAsync().ConfigureAwait(false);
            Console.WriteLine($"    Saved user: {saveUser.Name}");

            Console.WriteLine();
            Console.WriteLine("[11] BulkCopy - Bulk insert...");
            var bulkUsers = new List<User>();
            for (int i = 0; i < 1000; i++)
            {
                bulkUsers.Add(new User { Name = $"BulkUser_{i}", Age = 20 + i % 50, Score = 50 + i % 50, IsActive = i % 2 == 0, CreateTime = DateTime.UtcNow, Status = UserStatus.Active });
            }
            await db.BulkCopy<User>().BulkInsertAsync(bulkUsers).ConfigureAwait(false);
            Console.WriteLine($"    Bulk inserted {bulkUsers.Count} users.");

            Console.WriteLine();
            Console.WriteLine("[12] Transaction - UseTranAsync demo...");
            await db.UseTranAsync(async () =>
            {
                var txUser = new User { Name = "TransactionUser", Age = 99, Score = 99.9, IsActive = true, CreateTime = DateTime.UtcNow, Status = UserStatus.Active };
                await db.Insertable(txUser).ExecuteAsync().ConfigureAwait(false);
                Console.WriteLine("    Inserted user in transaction, auto-commit...");
            }).ConfigureAwait(false);
            var txCheck = await db.Queryable<User>().Where(u => u.Name == "TransactionUser").FirstAsync().ConfigureAwait(false);
            Console.WriteLine($"    Transaction user exists: {txCheck != null} (should be true)");

            Console.WriteLine();
            Console.WriteLine("=== All operations completed successfully! ===");
            Console.WriteLine("TORM is fully compatible with AOT compilation.");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error: {ex.Message}");
            Console.WriteLine(ex.StackTrace);
        }
        finally
        {
            if (File.Exists(dbPath))
            {
                try { File.Delete(dbPath); } catch { }
            }
        }
    }
}
