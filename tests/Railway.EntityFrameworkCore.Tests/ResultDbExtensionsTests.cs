using System.Data.Common;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Railway.Core;
using Xunit;

namespace Railway.EntityFrameworkCore.Tests;

public sealed class ResultDbExtensionsTests : IDisposable
{
    private static readonly Error NotFound = Error.NotFound("Member.NotFound", "Membro non trovato");
    private static readonly CancellationToken Canceled = new(canceled: true);

    // Il database in memoria vive finché la connessione resta aperta.
    private readonly SqliteConnection _connection = new("Data Source=:memory:");

    public ResultDbExtensionsTests()
    {
        _connection.Open();
        using var db = NewDb();
        db.Database.EnsureCreated();
        db.Add(new Member { Id = 1, Email = "ada@x.it", Age = 0, Cards = { new Card { Id = 10 } } });
        db.Add(new Member { Id = 2, Email = "bob@x.it", Age = 40, Nickname = "Bob", Sponsor = new Sponsor { Id = 7 } });
        db.SaveChanges();
    }

    public void Dispose() => _connection.Dispose();

    // Gli avvisi di EF sulle query fanno fallire i test: FirstOrErrorAsync non deve introdurne di suoi.
    private TestDb NewDb(params IInterceptor[] interceptors) =>
        new(new DbContextOptionsBuilder<TestDb>()
            .UseSqlite(_connection)
            .ConfigureWarnings(w => w.Throw(
                CoreEventId.RowLimitingOperationWithoutOrderByWarning,
                CoreEventId.FirstWithoutOrderByAndFilterWarning))
            .AddInterceptors(interceptors)
            .Options);

    // ---- FirstOrErrorAsync ----

    [Fact]
    public async Task FirstOrErrorAsync_NoRow_ReturnsSameErrorInstance()
    {
        using var db = NewDb();
        var custom = new MemberMissing(99);

        var result = await db.Members.Where(m => m.Id == 99).FirstOrErrorAsync(custom);

        Assert.Same(custom, result.Error);
    }

    [Fact]
    public async Task FirstOrErrorAsync_SeveralRows_ReturnsFirstInQueryOrder()
    {
        using var db = NewDb();

        var result = await db.Members.OrderByDescending(m => m.Id).FirstOrErrorAsync(NotFound);

        Assert.Equal(2, result.Value.Id);
    }

    [Fact]
    public async Task FirstOrErrorAsync_Entity_StaysTrackedWithItsIncludes()
    {
        using var db = NewDb();

        var member = (await db.Members.Include(m => m.Cards).Where(m => m.Id == 1).FirstOrErrorAsync(NotFound)).Value;
        member.Age = 37;
        await db.SaveChangesAsync();

        Assert.Equal(10, Assert.Single(member.Cards).Id);
        using var other = NewDb();
        Assert.Equal(37, (await other.Members.SingleAsync(m => m.Id == 1)).Age);
    }

    [Fact]
    public async Task FirstOrErrorAsync_AsNoTracking_IsRespected()
    {
        using var db = NewDb();

        await db.Members.AsNoTracking().Where(m => m.Id == 1).FirstOrErrorAsync(NotFound);

        Assert.Empty(db.ChangeTracker.Entries());
    }

    [Fact]
    public async Task FirstOrErrorAsync_ValueType_DistinguishesZeroFromNoRow()
    {
        using var db = NewDb();

        var zero = await db.Members.Where(m => m.Id == 1).Select(m => m.Age).FirstOrErrorAsync(NotFound);
        var missing = await db.Members.Where(m => m.Id == 99).Select(m => m.Age).FirstOrErrorAsync(NotFound);

        Assert.Equal(Result.Success(0), zero);
        Assert.Equal(Result.Failure<int>(NotFound), missing);
    }

    [Fact]
    public async Task FirstOrErrorAsync_NullProjection_IsSuccessHoldingNull()
    {
        using var db = NewDb();
        var ada = db.Members.Where(m => m.Id == 1);

        var column = await ada.Select(m => m.Nickname).FirstOrErrorAsync(NotFound);
        var nullableValue = await ada.Select(m => m.SponsorId).FirstOrErrorAsync(NotFound);
        var navigation = await ada.Select(m => m.Sponsor).FirstOrErrorAsync(NotFound);
        var excluded = await ada.Select(m => m.Nickname).Where(n => n != null).FirstOrErrorAsync(NotFound);

        Assert.Null(column.Value);
        Assert.Null(nullableValue.Value);
        Assert.Null(navigation.Value);
        Assert.Equal(NotFound, excluded.Error);
    }

    [Fact]
    public async Task FirstOrErrorAsync_ReadsOnlyOneRow()
    {
        var commands = new CommandLog();
        using var db = NewDb(commands);

        await db.Members.Where(m => m.Id > 0).FirstOrErrorAsync(NotFound);

        Assert.Contains("LIMIT 1", Assert.Single(commands.Texts));
    }

    [Fact]
    public async Task FirstOrErrorAsync_DatabaseErrors_Propagate()
    {
        using var db = NewDb();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            db.Members.Where(m => NotTranslatable(m.Email)).FirstOrErrorAsync(NotFound));

        db.Database.ExecuteSqlRaw("DROP TABLE Cards");
        await Assert.ThrowsAsync<SqliteException>(() =>
            db.Set<Card>().Where(c => c.Id == 10).FirstOrErrorAsync(NotFound));
    }

    [Fact]
    public async Task FirstOrErrorAsync_Canceled_Throws()
    {
        using var db = NewDb();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            db.Members.Where(m => m.Id == 1).FirstOrErrorAsync(NotFound, Canceled));
    }

    // ---- SaveChangesResultAsync ----

    [Fact]
    public async Task SaveChangesResultAsync_ReturnsRowsWritten()
    {
        using var db = NewDb();
        Assert.Equal(0, (await db.SaveChangesResultAsync()).Value);

        db.Add(new Member { Id = 3, Email = "c@x.it" });
        db.Add(new Member { Id = 4, Email = "d@x.it" });

        Assert.Equal(2, (await db.SaveChangesResultAsync()).Value);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SaveChangesResultAsync_RowChangedOrDeletedMeanwhile_IsConflict(bool deleted)
    {
        using var first = NewDb();
        using var second = NewDb();
        var mine = await first.Members.SingleAsync(m => m.Id == 2);
        var theirs = await second.Members.SingleAsync(m => m.Id == 2);
        if (deleted)
            second.Remove(theirs);
        else
            (theirs.Age, theirs.Version) = (41, 1);
        await second.SaveChangesAsync();
        (mine.Age, mine.Version) = (42, 1);

        var error = (await first.SaveChangesResultAsync()).Error;

        Assert.Equal((ErrorType.Conflict, "Db.Concurrency"), (error.Type, error.Code));
        var exception = Assert.IsType<DbUpdateConcurrencyException>(Assert.IsType<ExceptionError>(error).Exception);
        Assert.Same(mine, Assert.Single(exception.Entries).Entity);
        Assert.NotEqual(exception.Message, error.Message);
    }

    [Fact]
    public async Task SaveChangesResultAsync_UniqueViolation_IsExceptionErrorThatMapErrorCanRefine()
    {
        using var db = NewDb();
        db.Add(new Member { Id = 3, Email = "ada@x.it" });

        var result = await db.SaveChangesResultAsync();
        var mapped = result.MapError(e => e is ExceptionError
            { Exception: DbUpdateException { InnerException: SqliteException { SqliteExtendedErrorCode: 2067 } } }
                ? Error.Conflict("Member.EmailTaken", "Email già registrata")
                : e);

        Assert.Equal(("Exception", ErrorType.Unexpected), (result.Error.Code, result.Error.Type));
        Assert.Equal("Member.EmailTaken", mapped.Error.Code);
    }

    [Fact]
    public async Task SaveChangesResultAsync_CanceledBeforeStart_ThrowsAndWritesNothing()
    {
        using var db = NewDb();
        db.Add(new Member { Id = 3, Email = "c@x.it" });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => db.SaveChangesResultAsync(Canceled));

        using var other = NewDb();
        Assert.Equal(2, await other.Members.CountAsync());
    }

    [Fact]
    public async Task SaveChangesResultAsync_ProviderReportsCancellationWithOwnException_StillThrowsCancellation()
    {
        using var source = new CancellationTokenSource();
        using var db = NewDb(new CancelLikeSqlServer(source));
        db.Add(new Member { Id = 3, Email = "c@x.it" });

        var exception = await Assert.ThrowsAsync<OperationCanceledException>(() => db.SaveChangesResultAsync(source.Token));

        Assert.Equal(source.Token, exception.CancellationToken);
        Assert.IsType<DbUpdateException>(exception.InnerException);
    }

    private static bool NotTranslatable(string email) => email.Length > 3;

    private sealed record MemberMissing(int Id) : Error("Member.NotFound", "Membro non trovato", ErrorType.NotFound);

    private sealed class CommandLog : DbCommandInterceptor
    {
        public List<string> Texts { get; } = [];

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            Texts.Add(command.CommandText);
            return new(result);
        }
    }

    /// <summary>Annulla a comando in corso e lancia l'eccezione del provider invece di OperationCanceledException.</summary>
    private sealed class CancelLikeSqlServer(CancellationTokenSource source) : DbCommandInterceptor
    {
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            source.Cancel();
            throw new SqliteException("Operation cancelled by user.", 9);
        }
    }

    private sealed class TestDb(DbContextOptions<TestDb> options) : DbContext(options)
    {
        public DbSet<Member> Members => Set<Member>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Card>().ToTable("Cards");
            modelBuilder.Entity<Member>().HasIndex(m => m.Email).IsUnique();
            modelBuilder.Entity<Member>().Property(m => m.Version).IsConcurrencyToken();
        }
    }

    private sealed class Member
    {
        public int Id { get; set; }
        public required string Email { get; set; }
        public int Age { get; set; }
        public string? Nickname { get; set; }
        public int Version { get; set; }
        public int? SponsorId { get; set; }
        public Sponsor? Sponsor { get; set; }
        public List<Card> Cards { get; } = [];
    }

    private sealed class Card
    {
        public int Id { get; set; }
    }

    private sealed class Sponsor
    {
        public int Id { get; set; }
    }
}
