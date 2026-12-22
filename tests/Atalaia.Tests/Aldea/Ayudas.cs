using System.Collections.Immutable;
using Atalaia.Aldea;
using Atalaia.Motor;

namespace Atalaia.Tests.Aldea;

/// <summary>Las cuentas ficticias del boceto (<c>design/ventana/base/datos.js</c>), como las necesita la aldea.</summary>
internal static class Vecindario
{
    private const string T = "trabajando", E = "espera", L = "libre", F = "terminado";

    private static readonly (string Id, string Corto, string Sala, LucesDeCasa Luces, string[] Sesiones)[] Todas =
    [
        ("trabajo1", "Trabajo 1", "estudio", LucesDeCasa.Encendidas, [T, F, T]),
        ("trabajo2", "Trabajo 2", "despacho", LucesDeCasa.Encendidas, [L, E]),
        ("personal", "Personal", "dormitorio", LucesDeCasa.Tenues, []),
        ("google", "Google", "espacio", LucesDeCasa.Encendidas, [T]),
        ("laboratorio", "Laboratorio", "despacho", LucesDeCasa.Encendidas, [T, T, L, L]),
        ("docencia", "Docencia", "estudio", LucesDeCasa.Encendidas, [F]),
        ("proyectos", "Proyectos", "dormitorio", LucesDeCasa.Apagadas, []),
        ("equipo", "Equipo", "espacio", LucesDeCasa.Encendidas, [T, L]),
    ];

    /// <param name="desde">Desde cuándo están las sesiones que han terminado (ms del reloj del motor).</param>
    public static Vecina[] De(int n, string escenario = "normal", double desde = 0) => [.. Todas.Take(n).Select((c, i) =>
    {
        var (luces, sesiones, limite) = (c.Luces, (string[])c.Sesiones.Clone(), false);
        if (escenario == "limite" && c.Id == "trabajo1") (limite, sesiones) = (true, [L, L, L]);
        if (escenario == "limite" && c.Id == "trabajo2") sesiones[0] = T;
        if (escenario == "calma") sesiones = [.. sesiones.Select(s => s == E ? T : s)];
        if (escenario == "cerrado") (luces, sesiones) = (LucesDeCasa.Apagadas, []);
        var estado = sesiones.Contains(E) ? EstadoDeCasa.Espera : limite ? EstadoDeCasa.Limite : sesiones.Contains(T) ? EstadoDeCasa.Trabajando
            : luces == LucesDeCasa.Apagadas ? EstadoDeCasa.Cerrada : sesiones.Length > 0 ? EstadoDeCasa.Libre : EstadoDeCasa.Duerme;
        var sala = limite ? "limite" : luces == LucesDeCasa.Apagadas ? "cerrada" : sesiones.Length == 0 ? "durmiendo" : "activa";
        var enSala = new EstadoDeSala(Motor.Oro.LeerSala(sala), [.. sesiones.Select((s, k) =>
            new SesionEnSala(c.Id + k, Motor.Oro.LeerOcupante(s), s == F ? desde : 0))]);
        return new Vecina(c.Id, c.Corto, DisenoDeCasa.Todas[i], estado, luces, sesiones.Count(s => s == T), sesiones.Length,
            c.Sala == "espacio", c.Sala, enSala, sesiones.Contains(F));
    })];
}
