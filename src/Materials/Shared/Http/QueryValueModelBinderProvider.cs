using System.Reflection;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Materials.Shared.Http;

/// <summary>
/// Wiązanie prostych parametrów z zapytania i trasy tak jak w minimal API: wartość to cały
/// <c>StringValues.ToString()</c> (powtórzony klucz → wartości połączone przecinkiem), tekst zostaje tekstem (także
/// pusty), a inne typy przechodzą przez <c>TryParse(string, IFormatProvider)</c> z kulturą niezmienną — pusta albo
/// nieczytelna wartość to błąd wiązania zgłaszany przez <see cref="QueryBindingFailureFilter"/> (400
/// <c>bad_request</c> po filtrach tożsamości i języka, jak w minimal API).
/// </summary>
public sealed class QueryValueModelBinderProvider : IModelBinderProvider
{
    public IModelBinder? GetBinder(ModelBinderProviderContext context)
    {
        var source = context.BindingInfo.BindingSource;
        if (context.Metadata.IsComplexType || !(source == BindingSource.Query || source == BindingSource.Path))
            return null;

        var type = context.Metadata.UnderlyingOrModelType;
        if (type == typeof(string))
            return new QueryValueModelBinder(null);

        var parser = type.GetMethod("TryParse", BindingFlags.Public | BindingFlags.Static,
            [typeof(string), typeof(IFormatProvider), type.MakeByRefType()]);
        return parser is null ? null : new QueryValueModelBinder(parser);
    }
}
