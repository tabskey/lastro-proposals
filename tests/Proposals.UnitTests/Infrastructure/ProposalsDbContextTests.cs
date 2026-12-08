using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

using Proposals.Api.Domain;
using Proposals.Api.Infrastructure;

namespace Proposals.UnitTests.Infrastructure;

public class ProposalsDbContextTests
{
    private static IEntityType BuildProposalEntity()
    {
        var options = new DbContextOptionsBuilder<ProposalsDbContext>().UseSqlServer("Server=unused").Options;
        var context = new ProposalsDbContext(options);
        return context.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(Proposal))!;
    }

    [Fact]
    public void Model_Proposal_MapsToProposalsTable()
    {
        // Arrange
        var entity = BuildProposalEntity();

        // Act
        var table = entity.GetTableName();

        // Assert
        Assert.Equal("Proposals", table);
    }

    [Fact]
    public void Model_Id_IsKeyWithValueGeneratedNever()
    {
        // Arrange
        var entity = BuildProposalEntity();

        // Act
        var key = entity.FindPrimaryKey();
        var id = entity.FindProperty(nameof(Proposal.Id))!;

        // Assert
        Assert.NotNull(key);
        Assert.Equal([id], key.Properties);
        Assert.Equal(ValueGenerated.Never, id.ValueGenerated);
    }

    [Fact]
    public void Model_CustomerId_HasUniqueIndex()
    {
        // Arrange
        var entity = BuildProposalEntity();

        // Act
        var indexes = entity.GetIndexes()
            .Where(i => i.Properties.Select(p => p.Name).SequenceEqual([nameof(Proposal.CustomerId)]))
            .ToList();

        // Assert
        var index = Assert.Single(indexes);
        Assert.True(index.IsUnique);
    }

    [Fact]
    public void Model_Status_IsRequiredNonUnicodeVarchar10StoredAsString()
    {
        // Arrange
        var prop = BuildProposalEntity().FindProperty(nameof(Proposal.Status))!;

        // Act
        var converter = prop.GetValueConverter()!;

        // Assert
        Assert.Equal("varchar(10)", prop.GetColumnType());
        Assert.Equal(10, prop.GetMaxLength());
        Assert.False(prop.IsUnicode() ?? true);
        Assert.False(prop.IsNullable);
        Assert.NotNull(converter);
        Assert.Equal("Approved", converter.ConvertToProvider(ProposalStatus.Approved));
        Assert.Equal(ProposalStatus.Denied, converter.ConvertFromProvider("Denied"));
    }

    [Theory]
    [InlineData(nameof(Proposal.LimitPerCard), "decimal(18,2)")]
    [InlineData(nameof(Proposal.CreatedAt), "datetimeoffset")]
    public void Model_DecimalAndDateColumns_HaveExpectedColumnType(string property, string columnType)
    {
        // Arrange
        var prop = BuildProposalEntity().FindProperty(property)!;

        // Act
        var actual = prop.GetColumnType();

        // Assert
        Assert.Equal(columnType, actual);
    }
}
