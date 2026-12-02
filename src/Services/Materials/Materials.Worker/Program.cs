// Host przetwarzania w tle serwisu materiałów. Na razie bez usług: konsumenci magistrali i dostarczanie outboxa działają
// jeszcze w Materials.Api i przechodzą tutaj w zadaniu T4.
var builder = Host.CreateApplicationBuilder(args);

var host = builder.Build();
host.Run();
