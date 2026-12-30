using Orders.Api;
using Xunit;

namespace Orders.Api.Tests;

public class OrderMathTests
{
    [Fact]
    public void Total_multiplies_price_by_quantity() => Assert.Equal(30.00m, OrderMath.Total(10.00m, 3));
}
