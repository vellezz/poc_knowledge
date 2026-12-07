#:property PublishAot=false
// Token deweloperski (JWT HS256) dla rozwiązania uruchomionego w docker compose: ten sam wystawca i klucz co w
// docker-compose.yml, wszyscy odbiorcy (BFF-y i serwisy) i domyślnie wszystkie zakresy. Tylko do pracy lokalnej.
//
//   dotnet run tools/dev-token.cs
//   dotnet run tools/dev-token.cs -- --sub czytelnik-1 --scope "materials.catalog.read materials.activity media.access"
using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

const string Issuer = "http://dev-auth.local";
const string SigningKey = "materials-dev-signing-key-at-least-32-bytes-long";
string[] audiences = ["mental-bff", "fizjo-bff", "admin-bff", "materials-api", "media-api"];
const string AllScopes =
    "materials.catalog.read materials.activity materials.content.read materials.content.write materials.content.review " +
    "materials.content.publish materials.content.delete materials.dictionaries.write materials.search.reindex " +
    "media.read media.write media.delete media.access";

var subject = Option("--sub") ?? "redaktor-1";
var scope = Option("--scope") ?? AllScopes;
var hours = int.Parse(Option("--hours") ?? "8", System.Globalization.CultureInfo.InvariantCulture);
var now = DateTimeOffset.UtcNow;

var header = new Dictionary<string, object> { ["alg"] = "HS256", ["typ"] = "JWT" };
var payload = new Dictionary<string, object>
{
    ["iss"] = Issuer,
    ["sub"] = subject,
    ["aud"] = audiences,
    ["scope"] = scope,
    ["nbf"] = now.AddMinutes(-1).ToUnixTimeSeconds(),
    ["exp"] = now.AddHours(hours).ToUnixTimeSeconds(),
};

var unsigned = $"{Encode(JsonSerializer.SerializeToUtf8Bytes(header))}.{Encode(JsonSerializer.SerializeToUtf8Bytes(payload))}";
var signature = HMACSHA256.HashData(Encoding.UTF8.GetBytes(SigningKey), Encoding.UTF8.GetBytes(unsigned));
Console.WriteLine($"{unsigned}.{Encode(signature)}");

string? Option(string name)
{
    var index = Array.IndexOf(args, name);
    return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
}

static string Encode(byte[] bytes) => Base64Url.EncodeToString(bytes);
