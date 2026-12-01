using System.Globalization;
using System.Reflection;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Materials.Shared.Http;

/// <summary>Wiąże jeden parametr zapytania lub trasy (<see cref="QueryValueModelBinderProvider"/>).</summary>
public sealed class QueryValueModelBinder(MethodInfo? tryParse) : IModelBinder
{
    public Task BindModelAsync(ModelBindingContext bindingContext)
    {
        var value = bindingContext.ValueProvider.GetValue(bindingContext.ModelName);
        if (value == ValueProviderResult.None)
            return Task.CompletedTask; // brak parametru: wartość domyślna (null)

        var text = value.Values.ToString();
        if (tryParse is null)
        {
            bindingContext.Result = ModelBindingResult.Success(text);
            return Task.CompletedTask;
        }

        var arguments = new object?[] { text, CultureInfo.InvariantCulture, null };
        if ((bool)tryParse.Invoke(null, arguments)!)
        {
            bindingContext.Result = ModelBindingResult.Success(arguments[2]);
        }
        else
        {
            QueryBindingFailureFilter.MarkFailed(bindingContext.HttpContext);
            bindingContext.Result = ModelBindingResult.Failed();
        }

        return Task.CompletedTask;
    }
}
