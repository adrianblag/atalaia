using System.Windows;
using System.Windows.Automation;
using Atalaia.Cuentas;
using Atalaia.Estado;
using Atalaia.Panel.Vistas.Primitivas;

namespace Atalaia.Panel.Vistas;

/// <summary>
/// Hace lo que pide el botón de una <see cref="PreparacionDeCuenta"/> (o de un equipo sin cuentas): el mismo sitio para la
/// tarjeta, los primeros pasos, Ajustes y la aldea. Lo que no tiene con qué hacerse no se ofrece.
/// </summary>
/// <param name="darPermiso">Abre la caja del permiso para leer el uso (el id de la cuenta y el botón bajo el que va).</param>
/// <param name="abrirAjustes">Enseña Ajustes.</param>
public sealed class PasosDeCuenta(AccionesDelPanel acciones, Action<string, FrameworkElement>? darPermiso = null, Action? abrirAjustes = null)
{
    public bool Puede(AccionDeCuenta accion) => accion switch
    {
        AccionDeCuenta.AbrirApp => acciones.AbrirCuenta is not null,
        AccionDeCuenta.DarPermiso => darPermiso is not null && acciones.IniciarSesionDeUso is not null,
        AccionDeCuenta.Cancelar => acciones.CancelarInicio is not null,
        AccionDeCuenta.Releer => acciones.Releer is not null,
        AccionDeCuenta.DescargarClaude or AccionDeCuenta.DescargarAntigravity => acciones.Descargar is not null,
        AccionDeCuenta.AbrirGemini => acciones.AbrirGemini is not null,
        AccionDeCuenta.VolverABuscar => acciones.VolverABuscar is not null,
        AccionDeCuenta.AbrirAjustes => abrirAjustes is not null,
        _ => false,
    };

    /// <param name="cuenta">La cuenta del botón; null en lo que es del equipo (descargar, buscar…).</param>
    public void Hacer(AccionDeCuenta accion, FrameworkElement ancla, Cuenta? cuenta = null)
    {
        switch (accion)
        {
            case AccionDeCuenta.AbrirApp when cuenta is not null: acciones.AbrirCuenta?.Invoke(cuenta); break;
            case AccionDeCuenta.DarPermiso when cuenta is not null: darPermiso?.Invoke(cuenta.Id, ancla); break;
            case AccionDeCuenta.Cancelar when cuenta is not null: acciones.CancelarInicio?.Invoke(cuenta.Id); break;
            case AccionDeCuenta.Releer when cuenta is not null: acciones.Releer?.Invoke(cuenta.Id); break;
            case AccionDeCuenta.DescargarClaude: acciones.Descargar?.Invoke(AppDeCuenta.Claude); break;
            case AccionDeCuenta.DescargarAntigravity: acciones.Descargar?.Invoke(AppDeCuenta.Antigravity); break;
            case AccionDeCuenta.AbrirGemini: acciones.AbrirGemini?.Invoke(); break;
            case AccionDeCuenta.VolverABuscar: acciones.VolverABuscar?.Invoke(); break;
            case AccionDeCuenta.AbrirAjustes: abrirAjustes?.Invoke(); break;
        }
    }

    /// <summary>
    /// El botón de lo que le falta a <paramref name="cuenta"/>: principal si la hace avanzar; de caja si solo cancela o
    /// repite una lectura. Null si no hay nada que pulsar.
    /// </summary>
    internal BotonPixel? Boton(ModeloDePaso paso, Cuenta cuenta)
    {
        if (paso.Boton is not { } rotulo || !Puede(paso.Accion)) return null;
        var b = paso.Accion is AccionDeCuenta.Cancelar or AccionDeCuenta.Releer ? Botones.DeCaja(rotulo) : Botones.Primario(rotulo);
        AutomationProperties.SetName(b, paso.NombreBoton);
        AutomationProperties.SetHelpText(b, paso.Motivo);
        if (paso.Motivo.Length > 0) b.ToolTip = paso.Motivo;
        b.Click += (_, _) => Hacer(paso.Accion, b, cuenta);
        return b;
    }

    /// <summary>El glifo de lo que le falta: el de atención, en ámbar; el de hecho, como el texto que lleva al lado.</summary>
    internal static GlifoPixel Glifo(string glifo)
    {
        var g = new GlifoPixel(glifo);
        if (glifo == "atencion") g.Tinta("uso-ambar-texto");
        return g;
    }

    /// <summary>La cuenta de una ficha de Ajustes (que también las tiene ocultas), con lo que hace falta para abrirla.</summary>
    internal static Cuenta CuentaDe(FichaDeCuenta f) => new()
    {
        Id = f.Id, Nombre = f.Nombre, Plan = "", App = f.App, Sala = f.Sala, Abrir = "", EstadoApp = f.EstadoApp, SesionDeUso = f.SesionDeUso,
    };
}
