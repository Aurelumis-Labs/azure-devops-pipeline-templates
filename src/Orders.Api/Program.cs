using Orders.Api;

var app = WebApplication.CreateBuilder(args).Build();

app.MapGet("/", () => "orders-api");
app.MapGet("/healthz", () => "ok");
app.MapGet("/orders/total", (decimal price, int quantity) => OrderMath.Total(price, quantity));

app.Run();
