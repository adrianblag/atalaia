using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Atalaia.Diorama.Json;

// Convertidores de System.Text.Json para los tipos propios del contrato. Sin reflexión: cada enum tiene su tabla
// explícita y cada forma (color, par, punto, hora) se lee a mano. Lanzan JsonException con un mensaje en español;
// CargadorDiorama le añade la ruta del JSON.

/// <summary>Nombre JSON ↔ valor de un enum, con la lista explícita (sin leer atributos por reflexión).</summary>
internal sealed class TablaDeNombres<T> where T : struct, Enum
{
    private readonly T[] _valores;
    private readonly string[] _nombres;
    private readonly byte[][] _utf8;

    public TablaDeNombres(params (T Valor, string Nombre)[] tabla)
    {
        _valores = [.. tabla.Select(t => t.Valor)];
        _nombres = [.. tabla.Select(t => t.Nombre)];
        _utf8 = [.. _nombres.Select(Encoding.UTF8.GetBytes)];
        Lista = string.Join(", ", _nombres);
    }

    /// <summary>Los nombres válidos, para los mensajes.</summary>
    public string Lista { get; }

    public string Nombre(T valor)
    {
        for (var i = 0; i < _valores.Length; i++)
            if (EqualityComparer<T>.Default.Equals(_valores[i], valor)) return _nombres[i];
        throw new ArgumentOutOfRangeException(nameof(valor), valor, "Valor sin nombre en el JSON");
    }

    public bool TryValor(string nombre, out T valor)
    {
        for (var i = 0; i < _nombres.Length; i++)
            if (string.Equals(_nombres[i], nombre, StringComparison.Ordinal)) { valor = _valores[i]; return true; }
        valor = default;
        return false;
    }

    public T Leer(ref Utf8JsonReader lector)
    {
        for (var i = 0; i < _utf8.Length; i++)
            if (lector.ValueTextEquals(_utf8[i])) return _valores[i];
        throw new JsonException($"Valor desconocido «{lector.GetString()}»: se espera {Lista}");
    }
}

internal static class Tablas
{
    public static readonly TablaDeNombres<Plano> Plano = new((Diorama.Plano.Detras, "back"), (Diorama.Plano.Delante, "front"));
    public static readonly TablaDeNombres<Tema> Tema = new((Diorama.Tema.Claro, "light"), (Diorama.Tema.Oscuro, "dark"));
    public static readonly TablaDeNombres<Barra> Barra = new((Diorama.Barra.Claro, "claro"), (Diorama.Barra.Oscuro, "oscuro"));
    public static readonly TablaDeNombres<Cielo> Cielo = new(
        (Diorama.Cielo.Dia, "dia"), (Diorama.Cielo.Atardecer, "atardecer"), (Diorama.Cielo.Noche, "noche"));
    public static readonly TablaDeNombres<EstadoSala> EstadoSala = new(
        (Diorama.EstadoSala.Cerrada, "cerrada"), (Diorama.EstadoSala.Durmiendo, "durmiendo"),
        (Diorama.EstadoSala.Activa, "activa"), (Diorama.EstadoSala.Limite, "limite"));
    public static readonly TablaDeNombres<EstadoOcupante> EstadoOcupante = new(
        (Diorama.EstadoOcupante.Trabajando, "trabajando"), (Diorama.EstadoOcupante.Espera, "espera"),
        (Diorama.EstadoOcupante.Libre, "libre"), (Diorama.EstadoOcupante.Terminado, "terminado"),
        (Diorama.EstadoOcupante.Durmiendo, "durmiendo"), (Diorama.EstadoOcupante.Limite, "limite"));
    public static readonly TablaDeNombres<Luz> Luz = new(
        (Diorama.Luz.Fria, "fria"), (Diorama.Luz.Ambar, "ambar"), (Diorama.Luz.Tenue, "tenue"), (Diorama.Luz.Apagada, "apagada"));
    public static readonly TablaDeNombres<EstadoIcono> EstadoIcono = new(
        (Diorama.EstadoIcono.Reposo, "reposo"), (Diorama.EstadoIcono.Trabajando, "trabajando"),
        (Diorama.EstadoIcono.Espera, "espera"), (Diorama.EstadoIcono.Limite, "limite"), (Diorama.EstadoIcono.Terminado, "terminado"));
    public static readonly TablaDeNombres<TipoContraste> TipoContraste = new(
        (Diorama.TipoContraste.Texto, "texto"), (Diorama.TipoContraste.Glifo, "glifo"));
    public static readonly TablaDeNombres<PeloVisible> PeloVisible = new(
        (Diorama.PeloVisible.Todo, "all"), (Diorama.PeloVisible.Lados, "sides"), (Diorama.PeloVisible.Nada, "none"));
    // Los del estado de la app (Estado/), para leer demo.json.
    public static readonly TablaDeNombres<Atalaia.Estado.AppDeCuenta> AppDeCuenta = new(
        (Atalaia.Estado.AppDeCuenta.Claude, "claude"), (Atalaia.Estado.AppDeCuenta.Antigravity, "antigravity"));
    public static readonly TablaDeNombres<Atalaia.Estado.EstadoApp> EstadoApp = new(
        (Atalaia.Estado.EstadoApp.Abierta, "abierta"), (Atalaia.Estado.EstadoApp.SegundoPlano, "segundo"),
        (Atalaia.Estado.EstadoApp.Cerrada, "cerrada"));
    public static readonly TablaDeNombres<Atalaia.Estado.EstadoSesion> EstadoSesion = new(
        (Atalaia.Estado.EstadoSesion.Trabajando, "trabajando"), (Atalaia.Estado.EstadoSesion.Espera, "espera"),
        (Atalaia.Estado.EstadoSesion.Libre, "libre"), (Atalaia.Estado.EstadoSesion.Terminado, "terminado"));
    public static readonly TablaDeNombres<Atalaia.Estado.Peticion> Peticion = new(
        (Atalaia.Estado.Peticion.Permiso, "permiso"), (Atalaia.Estado.Peticion.Pregunta, "pregunta"));
    public static readonly TablaDeNombres<Atalaia.Estado.TipoErrorUso> TipoErrorUso = new(
        (Atalaia.Estado.TipoErrorUso.NoDisponible, "uso"), (Atalaia.Estado.TipoErrorUso.Desactualizado, "viejo"),
        (Atalaia.Estado.TipoErrorUso.SinSesion, "login"), (Atalaia.Estado.TipoErrorUso.OtraCuenta, "otra"),
        (Atalaia.Estado.TipoErrorUso.Caducado, "caducado"), (Atalaia.Estado.TipoErrorUso.SinPrograma, "programa"),
        (Atalaia.Estado.TipoErrorUso.PlanSinUso, "plan"));
}

/// <summary>Un enum como texto, también cuando es clave de diccionario.</summary>
internal abstract class ConvertidorDeNombres<T>(TablaDeNombres<T> tabla) : JsonConverter<T> where T : struct, Enum
{
    public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String) throw new JsonException($"Se espera un texto: {tabla.Lista}");
        return tabla.Leer(ref reader);
    }

    public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options) => writer.WriteStringValue(tabla.Nombre(value));

    public override T ReadAsPropertyName(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => tabla.Leer(ref reader);

    public override void WriteAsPropertyName(Utf8JsonWriter writer, T value, JsonSerializerOptions options) => writer.WritePropertyName(tabla.Nombre(value));
}

internal sealed class ConvertidorPlano() : ConvertidorDeNombres<Plano>(Tablas.Plano);
internal sealed class ConvertidorTema() : ConvertidorDeNombres<Tema>(Tablas.Tema);
internal sealed class ConvertidorBarra() : ConvertidorDeNombres<Barra>(Tablas.Barra);
internal sealed class ConvertidorCielo() : ConvertidorDeNombres<Cielo>(Tablas.Cielo);
internal sealed class ConvertidorEstadoSala() : ConvertidorDeNombres<EstadoSala>(Tablas.EstadoSala);
internal sealed class ConvertidorEstadoOcupante() : ConvertidorDeNombres<EstadoOcupante>(Tablas.EstadoOcupante);
internal sealed class ConvertidorLuz() : ConvertidorDeNombres<Luz>(Tablas.Luz);
internal sealed class ConvertidorEstadoIcono() : ConvertidorDeNombres<EstadoIcono>(Tablas.EstadoIcono);
internal sealed class ConvertidorTipoContraste() : ConvertidorDeNombres<TipoContraste>(Tablas.TipoContraste);
internal sealed class ConvertidorPeloVisible() : ConvertidorDeNombres<PeloVisible>(Tablas.PeloVisible);
internal sealed class ConvertidorAppDeCuenta() : ConvertidorDeNombres<Atalaia.Estado.AppDeCuenta>(Tablas.AppDeCuenta);
internal sealed class ConvertidorEstadoApp() : ConvertidorDeNombres<Atalaia.Estado.EstadoApp>(Tablas.EstadoApp);
internal sealed class ConvertidorEstadoSesion() : ConvertidorDeNombres<Atalaia.Estado.EstadoSesion>(Tablas.EstadoSesion);
internal sealed class ConvertidorPeticion() : ConvertidorDeNombres<Atalaia.Estado.Peticion>(Tablas.Peticion);
internal sealed class ConvertidorTipoErrorUso() : ConvertidorDeNombres<Atalaia.Estado.TipoErrorUso>(Tablas.TipoErrorUso);

/// <summary><c>"#RRGGBB"</c>.</summary>
internal sealed class ConvertidorRgb : JsonConverter<Rgb>
{
    public override Rgb Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => Leer(ref reader);

    public override void Write(Utf8JsonWriter writer, Rgb value, JsonSerializerOptions options) => writer.WriteStringValue(value.ToString());

    public static Rgb Leer(ref Utf8JsonReader reader)
    {
        var texto = reader.TokenType == JsonTokenType.String ? reader.GetString() : null;
        if (texto is null || !Rgb.TryParse(texto, out var color))
            throw new JsonException($"Color no válido: {Describir(ref reader)} (se espera \"#RRGGBB\", sin alfa)");
        return color;
    }

    internal static string Describir(ref Utf8JsonReader reader) =>
        reader.TokenType == JsonTokenType.String ? $"«{reader.GetString()}»" : reader.TokenType.ToString();
}

/// <summary><c>["#RRGGBB"]</c> o <c>["#claro", "#oscuro"]</c>.</summary>
internal sealed class ConvertidorColorPar : JsonConverter<ColorPar>
{
    public override ColorPar Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => Leer(ref reader);

    public override void Write(Utf8JsonWriter writer, ColorPar value, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        writer.WriteStringValue(value.Claro.ToString());
        if (value.EsPar) writer.WriteStringValue(value.Oscuro.ToString());
        writer.WriteEndArray();
    }

    public static ColorPar Leer(ref Utf8JsonReader reader)
    {
        const string forma = "un color es [\"#RRGGBB\"] o [\"#claro\", \"#oscuro\"]";
        if (reader.TokenType != JsonTokenType.StartArray) throw new JsonException($"Color no válido: {forma}");
        Span<Rgb> colores = stackalloc Rgb[2];
        var n = 0;
        while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
        {
            if (n == 2) throw new JsonException($"Color con más de dos valores: {forma}");
            colores[n++] = ConvertidorRgb.Leer(ref reader);
        }
        return n switch
        {
            1 => ColorPar.Uno(colores[0]),
            2 => ColorPar.Par(colores[0], colores[1]),
            _ => throw new JsonException($"Color sin valores: {forma}"),
        };
    }
}

/// <summary><c>{"o": ["#4A1D10"], "h": ["#F4A584", "#FBC9BA"], …}</c>: una letra o cifra por clave.</summary>
internal sealed class ConvertidorPaleta : JsonConverter<Paleta>
{
    public override Paleta Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartObject) throw new JsonException("Una paleta es un objeto {carácter: color}");
        var colores = new List<KeyValuePair<char, ColorPar>>();
        var vistos = new HashSet<char>();
        while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
        {
            var clave = reader.GetString() ?? "";
            if (clave.Length != 1 || !Paleta.EsCaracterValido(clave[0]))
                throw new JsonException($"Carácter de paleta no válido: «{clave}» (una sola letra o cifra; el punto es el transparente)");
            if (!vistos.Add(clave[0])) throw new JsonException($"Carácter repetido en la paleta: «{clave}»");
            reader.Read();
            colores.Add(new(clave[0], ConvertidorColorPar.Leer(ref reader)));
        }
        return new Paleta(colores);
    }

    public override void Write(Utf8JsonWriter writer, Paleta value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        foreach (var caracter in value.Caracteres)
        {
            writer.WritePropertyName(caracter.ToString());
            new ConvertidorColorPar().Write(writer, value[caracter], options);
        }
        writer.WriteEndObject();
    }
}

/// <summary>Dos enteros: <c>[a, b]</c>.</summary>
internal static class Pares
{
    public static (int A, int B) Leer(ref Utf8JsonReader reader, string que)
    {
        if (reader.TokenType != JsonTokenType.StartArray) throw new JsonException($"{que} es [a, b], dos enteros");
        Span<int> v = stackalloc int[2];
        var n = 0;
        while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
        {
            if (n == 2 || reader.TokenType != JsonTokenType.Number || !reader.TryGetInt32(out v[n]))
                throw new JsonException($"{que} es [a, b], dos enteros");
            n++;
        }
        if (n != 2) throw new JsonException($"{que} es [a, b], dos enteros");
        return (v[0], v[1]);
    }

    public static void Escribir(Utf8JsonWriter writer, int a, int b)
    {
        writer.WriteStartArray();
        writer.WriteNumberValue(a);
        writer.WriteNumberValue(b);
        writer.WriteEndArray();
    }
}

internal sealed class ConvertidorPunto : JsonConverter<Punto>
{
    public override Punto Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var (x, y) = Pares.Leer(ref reader, "Un punto");
        return new Punto(x, y);
    }

    public override void Write(Utf8JsonWriter writer, Punto value, JsonSerializerOptions options) => Pares.Escribir(writer, value.X, value.Y);
}

internal sealed class ConvertidorTamano : JsonConverter<Tamano>
{
    public override Tamano Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var (ancho, alto) = Pares.Leer(ref reader, "Un tamaño");
        return new Tamano(ancho, alto);
    }

    public override void Write(Utf8JsonWriter writer, Tamano value, JsonSerializerOptions options) => Pares.Escribir(writer, value.Ancho, value.Alto);
}

/// <summary><c>"HH:MM"</c> (salida y puesta del sol, ESQUEMA §10).</summary>
internal sealed class ConvertidorHoraMinuto : JsonConverter<TimeOnly>
{
    public override TimeOnly Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var texto = reader.TokenType == JsonTokenType.String ? reader.GetString() : null;
        if (texto is { Length: 5 } && texto[2] == ':'
            && int.TryParse(texto.AsSpan(0, 2), System.Globalization.NumberStyles.None, null, out var h)
            && int.TryParse(texto.AsSpan(3, 2), System.Globalization.NumberStyles.None, null, out var m)
            && h < 24 && m < 60)
            return new TimeOnly(h, m);
        throw new JsonException($"Hora no válida: {ConvertidorRgb.Describir(ref reader)} (se espera \"HH:MM\")");
    }

    public override void Write(Utf8JsonWriter writer, TimeOnly value, JsonSerializerOptions options) =>
        writer.WriteStringValue($"{value.Hour:00}:{value.Minute:00}");
}

/// <summary><c>["normal", "Normal"]</c>: id y nombre de un escenario de <c>demo.json</c>.</summary>
internal sealed class ConvertidorNombreEscenario : JsonConverter<NombreEscenario>
{
    public override NombreEscenario Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        const string forma = "Un nombre de escenario es [id, nombre]";
        if (reader.TokenType != JsonTokenType.StartArray) throw new JsonException(forma);
        var partes = new List<string>(2);
        while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
        {
            if (reader.TokenType != JsonTokenType.String || partes.Count == 2) throw new JsonException(forma);
            partes.Add(reader.GetString()!);
        }
        if (partes.Count != 2) throw new JsonException(forma);
        return new NombreEscenario(partes[0], partes[1]);
    }

    public override void Write(Utf8JsonWriter writer, NombreEscenario value, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        writer.WriteStringValue(value.Id);
        writer.WriteStringValue(value.Nombre);
        writer.WriteEndArray();
    }
}
