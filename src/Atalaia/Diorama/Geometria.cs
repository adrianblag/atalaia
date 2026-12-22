using System.Text.Json.Serialization;
using Atalaia.Diorama.Json;

namespace Atalaia.Diorama;

/// <summary>Un punto en píxeles de arte; en el JSON, <c>[x, y]</c> (anclas, <c>origin</c>, posiciones del cartel).</summary>
[JsonConverter(typeof(ConvertidorPunto))]
public readonly record struct Punto(int X, int Y)
{
    public override string ToString() => $"{X},{Y}";
}

/// <summary>Un tamaño en píxeles de arte; en el JSON, <c>[ancho, alto]</c> (<c>box</c>, <c>size</c>).</summary>
[JsonConverter(typeof(ConvertidorTamano))]
public readonly record struct Tamano(int Ancho, int Alto)
{
    public override string ToString() => $"{Ancho} × {Alto}";
}
