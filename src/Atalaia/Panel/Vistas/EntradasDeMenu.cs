using Atalaia.Ajustes;
using Atalaia.Estado;
using Atalaia.Idioma;

namespace Atalaia.Panel.Vistas;

/// <summary>
/// Lo que llevan los menús (40-pantallas.js: <c>menuBandeja</c>, <c>menuEngranaje</c>, <c>itemsCuenta</c> y
/// <c>terminales</c>). Lo que no tiene acción no se ofrece (lo de fases siguientes llega sin delegado) y los separadores
/// que se quedan sobrando se quitan.
/// </summary>
public static class EntradasDeMenu
{
    /// <summary>El menú del icono: «Abrir panel» (en negrita), «Abrir ventana grande», Ajustes, Más › terminales y Salir.</summary>
    /// <param name="atajo">El que abre el panel; <paramref name="atajoDeVentana"/>, el que abre la ventana grande.</param>
    public static IReadOnlyList<EntradaDeMenu> DelIcono(AccionesDelPanel acciones, IReadOnlyList<Cuenta> cuentas, Atajo? atajo, Atajo? atajoDeVentana = null) => Limpiar(
    [
        acciones.AbrirPanel is { } abrir
            ? new EntradaDeMenu { Texto = T.Menu_AbrirPanel, Pista = Pista(atajo), Defecto = true, Accion = abrir }
            : null,
        acciones.AbrirVentanaGrande is { } grande ? new EntradaDeMenu { Texto = T.Menu_AbrirVentana, Pista = Pista(atajoDeVentana), Accion = grande } : null,
        EntradaDeMenu.Separador,
        acciones.AbrirAjustes is { } ajustes ? new EntradaDeMenu { Texto = T.Menu_Ajustes, Accion = ajustes } : null,
        Mas(acciones, cuentas),
        Nueva(acciones),
        acciones.AlgoVaMal is { } mal ? new EntradaDeMenu { Texto = T.Menu_AlgoVaMal, Accion = () => mal("") } : null,
        EntradaDeMenu.Separador,
        acciones.Salir is { } salir ? new EntradaDeMenu { Texto = T.Menu_Salir, Accion = salir } : null,
    ]);

    /// <summary>El menú del engranaje: Ajustes (la vista, dentro del panel), Más › terminales y Salir.</summary>
    public static IReadOnlyList<EntradaDeMenu> DelEngranaje(AccionesDelPanel acciones, IReadOnlyList<Cuenta> cuentas, Action? ajustes) => Limpiar(
    [
        ajustes is not null ? new EntradaDeMenu { Texto = T.Menu_Ajustes, Accion = ajustes } : null,
        Mas(acciones, cuentas),
        Nueva(acciones),
        EntradaDeMenu.Separador,
        acciones.Salir is { } salir ? new EntradaDeMenu { Texto = T.Menu_Salir, Accion = salir } : null,
    ]);

    /// <summary>
    /// El «⋯» de una tarjeta: abrir (en negrita, lo mismo que el clic en la tarjeta), Gemini, segundo plano y cerrar del
    /// todo (desactivados con su porqué), el permiso para leer el uso si falta y los ajustes de la cuenta.
    /// </summary>
    /// <param name="iniciarSesion">Abre la caja del permiso para leer el uso (sin ella, no se ofrece).</param>
    /// <param name="cerrarDelTodo">«Cerrar del todo», con su confirmación (sin él, no se ofrece; en Antigravity, nunca).</param>
    public static IReadOnlyList<EntradaDeMenu> DeCuenta(AccionesDelPanel acciones, ModeloDeTarjeta modelo, Action? ajustesDeCuenta, Action? iniciarSesion = null,
        Action? cerrarDelTodo = null)
    {
        var c = modelo.Cuenta;
        var antigravity = c.App == AppDeCuenta.Antigravity;
        var abierta = c.EstadoApp != EstadoApp.Cerrada;
        return Limpiar(
        [
            acciones.AbrirCuenta is { } abrir
                ? new EntradaDeMenu { Texto = antigravity ? T.Menu_AbrirAntigravity : T.Menu_Abrir, Defecto = true, Accion = () => abrir(c) }
                : null,
            c.Gemini && acciones.AbrirGemini is { } gemini ? new EntradaDeMenu { Texto = T.Menu_AbrirGemini, Accion = gemini } : null,
            !antigravity && acciones.AbrirEnSegundoPlano is { } segundo
                ? new EntradaDeMenu
                {
                    Texto = T.Menu_SegundoPlano, Desactivada = abierta, Accion = () => segundo(c),
                    Pista = abierta ? c.EstadoApp == EstadoApp.SegundoPlano ? T.Menu_YaLoEsta : T.Menu_YaAbierta : null,
                }
                : null,
            !antigravity && cerrarDelTodo is not null
                ? new EntradaDeMenu { Texto = T.Menu_CerrarDelTodo, Desactivada = !abierta, Pista = abierta ? null : T.Menu_YaCerrada, Accion = cerrarDelTodo }
                : null,
            EntradaDeMenu.Separador,
            // Solo sale cuando falta (dado, se lleva en Ajustes de la cuenta).
            modelo.Paso is { Accion: AccionDeCuenta.DarPermiso } paso && iniciarSesion is not null
                ? new EntradaDeMenu
                {
                    Texto = T.Menu_IniciarUso, Pista = paso.Paso == PasoDeCuenta.Caducado ? T.Menu_Caducado : T.Menu_Falta, PistaAlerta = true, Accion = iniciarSesion,
                }
                : null,
            ajustesDeCuenta is not null ? new EntradaDeMenu { Texto = T.Menu_AjustesDeCuenta, Accion = ajustesDeCuenta } : null,
        ]);
    }

    /// <summary>
    /// «Más»: Claude Code de cada cuenta de Claude y agy de las de Antigravity, bajo el rótulo «En Terminal». Cada entrada
    /// lleva el glifo de su app, que es lo que las distingue. Null si no hay ninguna.
    /// </summary>
    public static IReadOnlyList<EntradaDeMenu>? Terminales(Action<Cuenta> abrir, IReadOnlyList<Cuenta> cuentas)
    {
        var usadas = new HashSet<char>();
        var lista = new List<EntradaDeMenu?> { EntradaDeMenu.Rotulo(T.Menu_EnTerminal, "terminal") };
        const string Pre = "Claude Code · ";
        foreach (var c in cuentas.Where(c => c.App == AppDeCuenta.Claude && !c.Terminal))
            lista.Add(new EntradaDeMenu { Texto = Marcar(Pre + Textos.NombreCorto(c.Nombre), Pre.Length, usadas), Glifo = "claude", Accion = () => abrir(c) });
        var agy = cuentas.Where(c => c.App == AppDeCuenta.Antigravity).ToList();
        if (agy.Count > 0 && lista.Count > 1) lista.Add(EntradaDeMenu.Separador);
        foreach (var c in agy)
            lista.Add(new EntradaDeMenu { Texto = Marcar("agy · " + c.Nombre, 0, usadas), Glifo = "antigravity", Accion = () => abrir(c) });
        return lista.Count > 1 ? Limpiar(lista) : null;
    }

    /// <summary>
    /// La letra de acceso de una terminal (<c>marcar</c> de la página): la cifra del final si no está usada («Trabajo 1»
    /// → «1»); si no, la primera letra o cifra libre desde <paramref name="desde"/>. Sin ninguna libre, sin «&amp;».
    /// </summary>
    internal static string Marcar(string texto, int desde, HashSet<char> usadas)
    {
        var i = texto.Length > 0 && char.IsAsciiDigit(texto[^1]) && !usadas.Contains(texto[^1]) ? texto.Length - 1 : -1;
        for (var j = desde; i < 0 && j < texto.Length; j++)
        {
            var c = char.ToLowerInvariant(texto[j]);
            if ((char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == 'ñ') && !usadas.Contains(c)) i = j;
        }
        if (i < 0) return texto;
        usadas.Add(char.ToLowerInvariant(texto[i]));
        return string.Concat(texto.AsSpan(0, i), "&", texto.AsSpan(i));
    }

    private static string? Pista(Atajo? atajo) => atajo is { } t ? string.Join('+', t.Teclas) : null;

    // Solo cuando hay una versión nueva: es el único aviso fuera de Ajustes.
    private static EntradaDeMenu? Nueva(AccionesDelPanel acciones) =>
        acciones.Actualizar is { } actualizar && acciones.VersionNueva?.Invoke() is { } version
            ? new EntradaDeMenu { Texto = Idiomas.Con(T.Menu_Actualizar, version), Accion = actualizar }
            : null;

    private static EntradaDeMenu? Mas(AccionesDelPanel acciones, IReadOnlyList<Cuenta> cuentas) =>
        acciones.AbrirTerminal is { } abrir && Terminales(abrir, cuentas) is { } sub ? new EntradaDeMenu { Texto = T.Menu_Mas, Submenu = sub } : null;

    // Sin huecos: fuera las que faltan y los separadores al principio, al final o seguidos.
    private static List<EntradaDeMenu> Limpiar(IEnumerable<EntradaDeMenu?> entradas)
    {
        var lista = new List<EntradaDeMenu>();
        foreach (var e in entradas)
        {
            if (e is null) continue;
            if (e.EsSeparador && (lista.Count == 0 || lista[^1].EsSeparador)) continue;
            lista.Add(e);
        }
        if (lista.Count > 0 && lista[^1].EsSeparador) lista.RemoveAt(lista.Count - 1);
        return lista;
    }
}
