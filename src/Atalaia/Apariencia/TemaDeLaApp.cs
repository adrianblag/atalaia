using System.Windows;
using Atalaia.Diorama;

namespace Atalaia.Apariencia;

/// <summary>
/// Pone en un ResourceDictionary (el de la app) los recursos de los tokens y cambia los colores en caliente cuando
/// cambia la apariencia: otro tema de la barra, contraste alto o sus colores, o el tamaño del texto. Quien use <c>DynamicResource</c> se
/// entera solo. Las medidas no van aquí: son de cada ventana (<see cref="MedidasDeVentana"/>).
/// </summary>
public sealed class TemaDeLaApp : IDisposable
{
    private readonly Tokens _tokens;
    private readonly IFuenteDeApariencia _fuente;
    private readonly ResourceDictionary _destino;
    private readonly Dictionary<Tema, ResourceDictionary> _porTema = [];
    private ResourceDictionary _fijos;
    private ResourceDictionary _colores;

    public TemaDeLaApp(Tokens tokens, IFuenteDeApariencia fuente, ResourceDictionary destino)
    {
        _tokens = tokens;
        _fuente = fuente;
        _destino = destino;
        Apariencia = fuente.Actual;
        _fijos = RecursosDeTokens.Fijos(tokens, Apariencia.EscalaDeTexto);
        _colores = ColoresDe(Apariencia);
        destino.MergedDictionaries.Add(_fijos);
        destino.MergedDictionaries.Add(_colores);
        fuente.Cambio += AlCambiar;
    }

    /// <summary>La apariencia que tienen puesta los diccionarios.</summary>
    public EstadoDeApariencia Apariencia { get; private set; }

    /// <summary>Los colores ya han cambiado (en el hilo de la interfaz). Para lo que no va por recursos, como el borde de DWM.</summary>
    public event EventHandler? ColoresCambiados;

    /// <summary>El color que tiene ahora un id del contrato, con contraste alto incluido.</summary>
    public Rgb Color(string id) =>
        Apariencia is { ContrasteAlto: true, ColoresDelSistema: { } sistema }
            ? PaletaDeContrasteAlto.Color(id, sistema)
            : _tokens.Colores[id].De(Apariencia.Tema);

    public void Dispose()
    {
        _fuente.Cambio -= AlCambiar;
        _destino.MergedDictionaries.Remove(_colores);
        _destino.MergedDictionaries.Remove(_fijos);
    }

    private void AlCambiar(object? sender, CambioDeApariencia e)
    {
        Apariencia = e.Actual;
        if (e.Anterior.EscalaDeTexto != e.Actual.EscalaDeTexto) Cambiar(ref _fijos, RecursosDeTokens.Fijos(_tokens, e.Actual.EscalaDeTexto));
        if (!e.CambianLosColores) return;
        Cambiar(ref _colores, ColoresDe(e.Actual));
        ColoresCambiados?.Invoke(this, EventArgs.Empty);
    }

    // Cambiar el diccionario entero (y no clave a clave) avisa una sola vez a todos los DynamicResource.
    private void Cambiar(ref ResourceDictionary puesto, ResourceDictionary nuevo)
    {
        var i = _destino.MergedDictionaries.IndexOf(puesto);
        if (i >= 0) _destino.MergedDictionaries[i] = nuevo;
        else _destino.MergedDictionaries.Add(nuevo);
        puesto = nuevo;
    }

    // Los dos temas se guardan (no cambian); el de contraste alto se rehace, porque depende de los colores del sistema.
    private ResourceDictionary ColoresDe(EstadoDeApariencia apariencia)
    {
        if (apariencia.ContrasteAlto && apariencia.ColoresDelSistema is not null) return RecursosDeTokens.Colores(_tokens, apariencia);
        if (!_porTema.TryGetValue(apariencia.Tema, out var d)) _porTema[apariencia.Tema] = d = RecursosDeTokens.Colores(_tokens, apariencia.Tema);
        return d;
    }
}
