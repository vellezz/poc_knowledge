namespace Materials.Catalog.Domain.Markup.Parsing;

/// <summary>
/// Parser nawiasu klamrowego z id i polami: <c>{#id pole=wartość pole2="wartość ze spacją"}</c>.
/// Nigdy nie odrzuca wejścia: to, czego nie rozumie, odkłada w <see cref="MarkupAttributes.Problems"/>,
/// żeby walidator zgłosił błąd z numerem linii zamiast zostawiać nawias jako zwykły tekst.
/// </summary>
internal static class AttributeSyntax
{
    /// <param name="text">Tekst zaczynający się od <c>{</c>, do końca linii.</param>
    public static MarkupAttributes Parse(ReadOnlySpan<char> text)
    {
        var result = new MarkupAttributes();
        var pos = 1; // za '{'

        while (true)
        {
            while (pos < text.Length && char.IsWhiteSpace(text[pos]))
            {
                pos++;
            }

            if (pos >= text.Length)
            {
                AddProblem(result, MarkupErrorCodes.InvalidFieldValue, "Brak zamykającego nawiasu „}” w polach.");
                return result;
            }

            if (text[pos] == '}')
            {
                var rest = text[(pos + 1)..].Trim();
                if (!rest.IsEmpty)
                {
                    AddProblem(result, MarkupErrorCodes.UnknownField, $"Niezrozumiały tekst „{rest}” po nawiasie z polami.");
                }

                return result;
            }

            if (text[pos] == '#')
            {
                var id = ReadBare(text, ref pos, start: pos + 1);
                if (result.Id is null)
                {
                    result.Id = id;
                }
                else
                {
                    AddProblem(result, MarkupErrorCodes.InvalidId, $"Podano więcej niż jeden identyfikator („#{result.Id}”, „#{id}”).");
                }

                continue;
            }

            var keyStart = pos;
            while (pos < text.Length && !char.IsWhiteSpace(text[pos]) && text[pos] is not ('=' or '}'))
            {
                pos++;
            }

            var key = text[keyStart..pos].ToString();
            if (pos >= text.Length || text[pos] != '=' || key.Length == 0)
            {
                var token = key.Length > 0 ? key : ReadBare(text, ref pos, start: pos);
                AddProblem(result, MarkupErrorCodes.UnknownField, $"Niezrozumiały zapis „{token}” w polach; oczekiwano „#id” albo „pole=wartość”.");
                continue;
            }

            pos++; // '='
            if (pos < text.Length && text[pos] == '"')
            {
                var closing = text[(pos + 1)..].IndexOf('"');
                if (closing < 0)
                {
                    AddProblem(result, MarkupErrorCodes.InvalidFieldValue, $"Niezamknięty cudzysłów w polu „{key}”.");
                    return result;
                }

                result.Fields.Add(new(key, text.Slice(pos + 1, closing).ToString()));
                pos += closing + 2;
            }
            else
            {
                result.Fields.Add(new(key, ReadBare(text, ref pos, start: pos)));
            }
        }
    }

    private static string ReadBare(ReadOnlySpan<char> text, ref int pos, int start)
    {
        pos = start;
        while (pos < text.Length && !char.IsWhiteSpace(text[pos]) && text[pos] != '}')
        {
            pos++;
        }

        return text[start..pos].ToString();
    }

    private static void AddProblem(MarkupAttributes attributes, string code, string message) =>
        attributes.Problems.Add(new(code, message));
}
