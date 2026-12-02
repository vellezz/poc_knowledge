using System.Reflection;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Materials.Api.Http;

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
