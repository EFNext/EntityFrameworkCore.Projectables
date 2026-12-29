using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EntityFrameworkCore.Projectables.FunctionalTests;

public class Issue227Tests
{
    public class Item
    {
        public int Id { get; set; }
        public int? Value { get; set; }
        public bool Flag { get; set; }

        [Projectable]
        public bool Matches(int mode) => Value == null || mode switch
        {
            0 => Flag,
            _ => true
        };

        [Projectable]
        public bool MatchesGuard(int mode) => mode switch
        {
            0 when Value == null || mode switch { 1 => true, _ => Flag } => Value == null,
            _ => true
        };
    }

    private class TestContext : DbContext
    {
        public DbSet<Item> Items => Set<Item>();

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) =>
            optionsBuilder.UseSqlite("Data Source=:memory:").UseProjectables();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void SwitchOperandPreservesShortCircuiting(int mode)
    {
        using var context = new TestContext();
        context.Database.OpenConnection();
        context.Database.EnsureCreated();
        var items = new[]
        {
            new Item(),
            new Item { Value = 1 },
            new Item { Value = 1, Flag = true }
        };
        context.Items.AddRange(items);
        context.SaveChanges();

        var expected = items.Where(item => item.Matches(mode)).Select(item => item.Id);
        var actual = context.Items
            .Where(item => item.Matches(mode))
            .OrderBy(item => item.Id)
            .Select(item => item.Id);

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void NestedSwitchInGuardCannotSelectAnUnmatchedArm()
    {
        using var context = new TestContext();
        context.Database.OpenConnection();
        context.Database.EnsureCreated();
        var item = new Item { Value = 1 };
        context.Items.Add(item);
        context.SaveChanges();

        Assert.True(item.MatchesGuard(1));
        Assert.True(context.Items.Any(i => i.MatchesGuard(1)));
    }
}
