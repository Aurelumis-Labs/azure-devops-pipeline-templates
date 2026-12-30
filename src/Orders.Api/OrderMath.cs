namespace Orders.Api;

public static class OrderMath
{
    public static decimal Total(decimal price, int quantity) => price * quantity;
}
