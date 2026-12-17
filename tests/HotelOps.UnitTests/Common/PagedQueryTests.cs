using HotelOps.Application.Common.Models;

namespace HotelOps.UnitTests.Common;

public sealed class PagedQueryTests
{
    [Theory]
    [InlineData(500, 100)] // Doküman Bölüm 19: maksimum pageSize 100
    [InlineData(0, 1)]
    [InlineData(-5, 1)]
    [InlineData(25, 25)]
    public void PageSize_is_clamped_between_1_and_100(int requested, int expected)
    {
        new PagedQuery { PageSize = requested }.PageSize.Should().Be(expected);
    }

    [Fact]
    public void PageNumber_below_one_becomes_one()
    {
        new PagedQuery { PageNumber = 0 }.PageNumber.Should().Be(1);
    }

    [Fact]
    public void PagedResult_calculates_total_pages()
    {
        var result = new PagedResult<int>([], PageNumber: 2, PageSize: 20, TotalCount: 45);

        result.TotalPages.Should().Be(3);
        result.HasPreviousPage.Should().BeTrue();
        result.HasNextPage.Should().BeTrue();
    }
}
