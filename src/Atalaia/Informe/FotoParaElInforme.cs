using System.Collections.Immutable;
using Atalaia.Estado;

namespace Atalaia.Informe;

/// <summary>
/// Lo que el informe necesita de otras áreas, tal como está en este momento: lo rellena <c>App.Cableado.cs</c>. Lleva
/// nombres de cuentas y títulos de sesiones: sirve para quitarlos, y al informe solo pasa lo que no dice de quién es.
/// </summary>
public sealed record FotoParaElInforme
{
    /// <summary>Lo que se sabe cuando no se sabe nada.</summary>
    public static FotoParaElInforme Vacia { get; } = new();

    /// <summary>Las cuentas del panel, con sus sesiones (<c>FuenteDeEstado.Instantanea.Cuentas</c>).</summary>
    public ImmutableArray<Cuenta> Cuentas { get; init; } = [];

    /// <summary>Los ids y los nombres de las cuentas ocultas: no salen en el informe, pero sus nombres pueden estar en el registro.</summary>
    public ImmutableArray<string> CuentasOcultas { get; init; } = [];

    /// <summary>Los correos que conozca la app. Los demás se reconocen por su forma.</summary>
    public ImmutableArray<string> Correos { get; init; } = [];

    /// <summary>El <c>claude.exe</c> de Claude Code con el que se lee el uso; null si no se encuentra.</summary>
    public string? ClaudeCode { get; init; }

    /// <summary>El <c>agy.exe</c>; null si no está.</summary>
    public string? Agy { get; init; }

    /// <summary>El <c>Antigravity.exe</c>; null si no está.</summary>
    public string? Antigravity { get; init; }

    /// <summary>El <c>Gemini.exe</c>; null si no está.</summary>
    public string? Gemini { get; init; }

    // La fila «Terminal» no es una cuenta: solo cuentan los títulos de sus sesiones.
    internal IEnumerable<Cuenta> CuentasDelInforme => Cuentas.Where(c => !c.Terminal);
}
