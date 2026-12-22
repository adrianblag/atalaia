using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Atalaia.Ajustes;
using Atalaia.Comun;
using Atalaia.Estado;
using Atalaia.Idioma;
using Atalaia.Informe;
using Atalaia.Panel.Vistas.Primitivas;

namespace Atalaia.Panel.Vistas;

/// <summary>
/// «Algo va mal», una vista dentro del panel: la persona cuenta qué ha pasado y su Claude lo mira, o se prepara un informe; lo
/// ve entero y elige con qué enviarlo. Nada se envía solo. Lo empezado sigue aunque el panel se oculte (al pasar a Claude o al
/// navegador): cuando Claude acaba el informe, el panel vuelve a salir con él.
/// </summary>
public sealed class VistaAlgoVaMal : UserControl
{
    private enum Punto { Inicio, EnClaude, Informe }

    // Las de correo. GitHub va aparte: es pública.
    private static readonly ViaDeEnvio[] Correos = [ViaDeEnvio.Correo, ViaDeEnvio.Gmail, ViaDeEnvio.Outlook, ViaDeEnvio.OutlookDeEmpresa];

    private readonly AccionesDelInforme _acciones;
    private readonly AlmacenDeAjustes _almacen;
    private readonly IAnfitrionDelPanel? _anfitrion;
    private readonly Action _volver, _ensenar;
    private readonly TextBlock _titulo = Recursos.Texto("", "nombre");
    private readonly Pila _cuerpo = new();
    private readonly Pila _caminos = new();
    private readonly CampoPixel _campo = new(variasLineas: true) { Tag = "campo", Ejemplo = T.Mal_Ejemplo, MinLines = 3, MaxLines = 5, MaxLength = 2000 };
    private readonly List<IReadOnlyList<Control>> _filas = [];
    private Punto _punto;
    private IReadOnlyList<Cuenta> _quien = [];
    private string? _cuenta, _dado;
    private InformePreparado? _informe;
    private string? _delAgente;
    private CancellationTokenSource? _espera;
    private (string Texto, bool Alerta)? _dice;
    private bool _ocupada, _enviado, _repetible;
    private int _turno;

    /// <param name="volver">Vuelve a donde estaba (las tarjetas o Ajustes).</param>
    /// <param name="ensenar">Saca el panel con esta vista: Claude ha escrito el informe.</param>
    public VistaAlgoVaMal(AccionesDelInforme acciones, AlmacenDeAjustes almacen, IAnfitrionDelPanel? anfitrion, Action volver, Action ensenar)
    {
        (_acciones, _almacen, _anfitrion, _volver, _ensenar) = (acciones, almacen, anfitrion, volver, ensenar);
        Focusable = false;
        AutomationProperties.SetName(this, T.Fallo_AlgoVaMal);
        KeyboardNavigation.SetDirectionalNavigation(this, KeyboardNavigationMode.None);
        AutomationProperties.SetName(_campo, T.Mal_QueHaPasado);

        Atras = Botones.Icono(new GlifoPixel("flecha") { Espejo = true }, T.Ajustes_Volver);
        Atras.Click += (_, _) => _volver();
        var cabecera = new Fila { Children = { Atras, _titulo } };
        cabecera.ConMedida(Fila.HuecoProperty, "espaciado-2").ConMedida(MinHeightProperty, "boton-icono").Margen(null, null, null, "espaciado-1");
        _cuerpo.ConMedida(Pila.HuecoProperty, "espaciado-4");
        _cuerpo.Margen("px:tarjeta-marco+espaciado-4", "espaciado-2", "px:tarjeta-marco+espaciado-4", "espaciado-4");
        _caminos.ConMedida(Pila.HuecoProperty, "espaciado-4");
        Content = new Pila { Children = { cabecera, _cuerpo } };
        PreviewKeyDown += AlPulsarTecla;
    }

    public BotonPixel Atras { get; }

    /// <summary>Hay algo que se perdería: al volver a abrir el panel, la vista sale donde estaba.</summary>
    public bool AMedias => _punto != Punto.Inicio || !string.IsNullOrWhiteSpace(_campo.Text);

    /// <summary>Lo que se está diciendo tras elegir algo, para las pruebas.</summary>
    internal string? Dice => _dice?.Texto;

    internal CampoPixel Campo => _campo;

    /// <summary>La confirmación de GitHub abierta, para las pruebas.</summary>
    internal CajaDeGitHub? CajaDeGitHub { get; private set; }

    /// <summary>Se abre la vista: donde se quedó o, con el texto de otro fallo, desde el principio.</summary>
    public void Mostrar(string? texto = null)
    {
        if (!string.IsNullOrWhiteSpace(texto) && texto != _dado)
        {
            Reiniciar();
            _campo.Text = _dado = texto;
        }
        if (_punto == Punto.Informe) HaCambiado();
        Pintar(_punto switch { Punto.Inicio => "campo", Punto.EnClaude => "abrir", _ => "informe" });
        if (_punto == Punto.Inicio) Buscar();
    }

    /// <summary>La persona sale de la vista (no es que el panel se oculte): lo enviado ya está, y un fallo sin tocar se olvida.</summary>
    internal void AlDejarla()
    {
        if (_enviado || _punto == Punto.Inicio && _campo.Text == _dado) Reiniciar();
    }

    private void Reiniciar()
    {
        _turno++;
        _espera?.Cancel();
        (_espera, _informe, _delAgente, _dado, _dice) = (null, null, null, null, null);
        (_punto, _enviado, _ocupada) = (Punto.Inicio, false, false);
        _campo.Text = "";
    }

    // Quién puede mirarlo se sabe enseguida, pero en otro hilo: la vista no espera.
    private async void Buscar()
    {
        try
        {
            _quien = await _acciones.QuienPuedeMirarlo();
        }
        catch (Exception ex)
        {
            Registro.Error("Informe", "No se sabe qué Claude puede mirarlo", ex);
            _quien = [];
        }
        if (_quien.All(c => c.Id != _cuenta)) _cuenta = _quien.Count > 0 ? _quien[0].Id : null;
        if (_punto == Punto.Inicio && !_ocupada) PintarCaminos();
    }

    // ───── Lo que hace ─────

    /// <summary>Prepara el informe y, con <paramref name="conClaude"/>, abre Claude en su carpeta.</summary>
    private Task PrepararAsync(BotonPixel boton, bool conClaude) => HacerAsync(boton, T.Mal_NoSePrepara, async sigue =>
    {
        var informe = await _acciones.Preparar(_campo.Text);
        if (!sigue()) return;
        (_informe, _delAgente, _dice) = (informe, null, null);
        if (!conClaude || informe.EnlaceDeClaude is null)
        {
            if (conClaude) _dice = (T.Mal_SinCarpeta, true);
            Ir(Punto.Informe, "informe");
            return;
        }
        if (!await AbrirClaudeAsync(sigue)) return;
        Ir(Punto.EnClaude, "abrir");
        Esperar(informe);
    });

    private async Task<bool> AbrirClaudeAsync(Func<bool> sigue)
    {
        if (_cuenta is not { } cuenta || _informe?.EnlaceDeClaude is not { } enlace) return false;
        var motivo = await _acciones.AbrirEnClaude(cuenta, enlace);
        if (!sigue()) return false;
        _dice = motivo is null ? null : (Idiomas.Con(T.Fallo_NoSeAbre, "Claude") + (motivo.Length > 0 ? ": " + motivo : ""), true);
        return motivo is null;
    }

    private async void Esperar(InformePreparado informe)
    {
        _espera?.Cancel();
        var espera = _espera = new CancellationTokenSource();
        try
        {
            var texto = await informe.EsperarAsync(espera.Token);
            if (espera.IsCancellationRequested) return;
            (_punto, _delAgente, _dice) = (Punto.Informe, texto, null);
            _ensenar();
        }
        catch (OperationCanceledException)
        {
            // Lo envía sin esperar, o ya está arreglado.
        }
        catch (Exception ex)
        {
            Registro.Error("Informe", "Se ha dejado de esperar el informe de Claude", ex);
        }
    }

    private void DejarDeEsperar()
    {
        _espera?.Cancel();
        _delAgente = _informe?.LeerDelAgente();
        _dice = null;
        Ir(Punto.Informe, "informe");
    }

    private void Cerrar()
    {
        Reiniciar();
        _volver();
    }

    // Se envía lo que se ha visto: si Claude lo ha escrito o cambiado después, antes hay que verlo.
    private bool HaCambiado()
    {
        if (_informe?.LeerDelAgente() is not { } ahora || ahora == _delAgente) return false;
        _delAgente = ahora;
        _dice = (T.Mal_HaCambiado, true);
        return true;
    }

    private void Elegir(ViaDeEnvio via, BotonPixel boton)
    {
        if (_ocupada) return;
        if (HaCambiado())
        {
            Pintar("informe");
            return;
        }
        if (via == ViaDeEnvio.GitHub && _anfitrion is not null) CajaDeGitHub = CajaDeGitHub.Abrir(_anfitrion, boton, () => _ = EnviarAsync(via, boton));
        else _ = EnviarAsync(via, boton);
    }

    private Task EnviarAsync(ViaDeEnvio via, BotonPixel boton) => HacerAsync(boton, Idiomas.Con(T.Envio_NoSeAbre, Envio.Direccion), async sigue =>
    {
        var fin = await _acciones.Salidas.EnviarAsync(_informe!, _delAgente, via);
        if (!sigue()) return;
        var abierto = fin is not (FinDeEnvio.SinCorreo or FinDeEnvio.NoSeAbre);
        _enviado |= abierto;
        if (abierto && via != ViaDeEnvio.GitHub) _almacen.Cambiar(a => a with { General = a.General with { ViaDeEnvio = via } });
        Contar(fin);
        Pintar(abierto ? "listo" : via.ToString());
    });

    private void Contar(FinDeEnvio fin)
    {
        _repetible = fin is FinDeEnvio.Copiado or FinDeEnvio.SinCopiar;
        _dice = (SalidasDelInforme.Dice(fin), fin is not (FinDeEnvio.Copiado or FinDeEnvio.EnGitHub));
    }

    private Task CopiarOtraVezAsync(BotonPixel boton) => HacerAsync(boton, T.Mal_NoSeCopia, async sigue =>
    {
        if (HaCambiado())
        {
            Pintar("informe");
            return;
        }
        var copiado = await _informe!.EmpaquetarAsync() is { } zip && await _acciones.Salidas.CopiarArchivoAsync(zip);
        if (!sigue()) return;
        Contar(copiado ? FinDeEnvio.Copiado : FinDeEnvio.SinCopiar);
        Pintar("repetir");
    });

    private Task CopiarTextoAsync(BotonPixel boton) => HacerAsync(boton, T.Mal_NoSeCopia, async sigue =>
    {
        var copiado = await _acciones.Salidas.CopiarTextoAsync(TextoDelInforme.ReplaceLineEndings());
        if (!sigue()) return;
        // Pone fin a lo de antes: en el portapapeles ya no está el archivo.
        _dice = copiado ? (Idiomas.Con(T.Mal_TextoCopiado, Envio.Direccion), false) : (T.Mal_NoSeCopia, true);
        Pintar("copiar");
    });

    private void AbrirCarpeta(string carpeta)
    {
        if (_acciones.Salidas.AbrirCarpeta(carpeta)) return;
        _dice = (T.Mal_NoSeAbreLaCarpeta, true);
        Pintar("carpeta");
    }

    // De una en una. «sigue» dice si mientras tanto no se ha empezado con otra cosa.
    private async Task HacerAsync(BotonPixel boton, string siFalla, Func<Func<bool>, Task> hacer)
    {
        if (_ocupada) return;
        _ocupada = true;
        var turno = _turno;
        var rotulo = _punto == Punto.Inicio ? boton.Content as TextBlock : null;
        var antes = rotulo?.Text;
        rotulo?.Text = T.Mal_Preparando;
        var roto = false;
        try
        {
            await hacer(() => turno == _turno);
        }
        catch (Exception ex)
        {
            Registro.Error("Informe", "No ha salido lo que se ha pedido en «Algo va mal»", ex);
            roto = true;
            if (turno == _turno) _dice = (siFalla, true);
        }
        if (turno != _turno) return;
        _ocupada = false;
        rotulo?.Text = antes;
        if (roto || _dice is { Alerta: true } && _punto == Punto.Inicio) Pintar((string)boton.Tag);
    }

    // ───── Lo que se ve ─────

    private string TextoDelInforme => _delAgente ?? _informe?.TextoBasico ?? "";

    private void Ir(Punto punto, string foco)
    {
        _punto = punto;
        (Parent as ScrollViewer)?.ScrollToTop();
        Pintar(foco);
    }

    /// <param name="foco">El <c>Tag</c> del mando que se queda con el foco.</param>
    private void Pintar(string foco)
    {
        _cuerpo.Children.Clear();
        _filas.Clear();
        _filas.Add([Atras]);
        switch (_punto)
        {
            case Punto.Inicio: PintarInicio(); break;
            case Punto.EnClaude: PintarEnClaude(); break;
            default: PintarInforme(); break;
        }
        Dispatcher.BeginInvoke(() =>
        {
            if (IsVisible && _filas.SelectMany(f => f).FirstOrDefault(c => c.Tag as string == foco) is { } c) Navegacion.Enfocar(c, EntradaReciente.EsTeclado);
        }, DispatcherPriority.Loaded);
    }

    private void PintarInicio()
    {
        _titulo.Text = T.Fallo_AlgoVaMal;
        _cuerpo.Children.Add(Parrafo(T.Mal_QueHaPasado, "nombre"));
        _cuerpo.Children.Add(_campo);
        _campo.CaretIndex = _campo.Text.Length;
        _cuerpo.Children.Add(_caminos);
        PintarCaminos();
    }

    private void PintarCaminos()
    {
        _caminos.Children.Clear();
        _filas.Clear();
        _filas.Add([Atras]);
        _filas.Add([_campo]);
        if (_quien.Count > 0)
        {
            var claude = Boton(Botones.Primario(T.Mal_QueLoMireClaude), "claude", b => _ = PrepararAsync(b, conClaude: true));
            AutomationProperties.SetHelpText(claude, T.Mal_ClaudeTexto);
            var mandos = new List<BotonPixel> { claude };
            if (_quien.Count > 1 && _anfitrion is not null) mandos.Add(EleccionDeCuenta());
            Camino(mandos, T.Mal_ClaudeTexto);
        }
        var preparar = Boton(_quien.Count > 0 ? Botones.DeCaja(T.Mal_Preparar) : Botones.Primario(T.Mal_Preparar), "preparar", b => _ = PrepararAsync(b, conClaude: false));
        AutomationProperties.SetHelpText(preparar, _quien.Count > 0 ? T.Mal_PrepararTexto : T.Mal_Privacidad);
        Camino([preparar], _quien.Count > 0 ? T.Mal_PrepararTexto : null);
        if (_dice is { } d) _caminos.Children.Add(Aviso(d));
        _caminos.Children.Add(Parrafo(T.Mal_Privacidad, color: "texto-suave"));

        void Camino(IReadOnlyList<BotonPixel> botones, string? texto)
        {
            var camino = new Pila { Children = { Mandos(botones) } };
            camino.ConMedida(Pila.HuecoProperty, "espaciado-2");
            if (texto is not null) camino.Children.Add(Parrafo(texto, color: "texto-suave"));
            _caminos.Children.Add(camino);
        }
    }

    // Con qué cuenta se abre: su nombre y, al pulsarlo, las demás.
    private BotonPixel EleccionDeCuenta()
    {
        var elegida = _quien.First(c => c.Id == _cuenta);
        var b = Boton(Botones.DeCaja(""), "cuenta", b =>
        {
            if (_ocupada) return;
            MenuAbierto.EnPanel(_anfitrion!, b,
            [
                .. _quien.Select(c => new EntradaDeMenu
                {
                    Texto = c.Nombre, Defecto = c.Id == _cuenta, Glifo = "claude",
                    Accion = () =>
                    {
                        _cuenta = c.Id;
                        Pintar("cuenta");
                    },
                }),
            ], b.ToolTip as string ?? "", EntradaReciente.EsTeclado, b);
        });
        var fila = new Fila { Children = { Recursos.Texto(Textos.NombreCorto(elegida.Nombre)), new GlifoPixel("chevron") } };
        b.Content = fila.ConMedida(Fila.HuecoProperty, "pildora-hueco");
        b.ToolTip = Idiomas.Con(T.Mal_Cuenta, elegida.Nombre);
        AutomationProperties.SetName(b, Idiomas.Con(T.Mal_Cuenta, elegida.Nombre));
        return b;
    }

    private void PintarEnClaude()
    {
        _titulo.Text = T.Mal_AhoraEnClaude;
        _cuerpo.Children.Add(Parrafo(T.Mal_PulsaIntro));
        var abrir = Boton(Botones.DeCaja(T.Mal_AbrirOtraVez), "abrir", b => _ = HacerAsync(b, Idiomas.Con(T.Fallo_NoSeAbre, "Claude"), async sigue =>
        {
            if (!await AbrirClaudeAsync(sigue) && sigue()) Pintar("abrir");
        }));
        AutomationProperties.SetHelpText(abrir, T.Mal_PulsaIntro);
        _cuerpo.Children.Add(Mandos([abrir, Boton(Botones.DeCaja(T.Mal_EnviarSinEsperar), "sin", _ => DejarDeEsperar())]));
        if (_dice is { } d) _cuerpo.Children.Add(Aviso(d));
        var raya = new Border();
        raya.ConPincel(Border.BackgroundProperty, "panel-borde").ConPixel(HeightProperty, "raya");
        _cuerpo.Children.Add(raya);
        _cuerpo.Children.Add(Parrafo(T.Mal_YaArreglado));
        _cuerpo.Children.Add(Mandos([Boton(Botones.DeCaja(T.Mal_SiCerrar), "cerrar", _ => Cerrar())]));
    }

    private void PintarInforme()
    {
        _titulo.Text = _delAgente is null ? T.Mal_ElInforme : T.Mal_ElInformeDeClaude;
        var texto = new CampoPixel(variasLineas: true) { Tag = "informe", Text = TextoDelInforme, IsReadOnly = true, IsReadOnlyCaretVisible = true, MinLines = 13, MaxLines = 13 };
        AutomationProperties.SetName(texto, _titulo.Text);
        _cuerpo.Children.Add(texto);
        _filas.Add([texto]);
        var carpeta = _informe?.Carpeta;
        if (carpeta is not null) _cuerpo.Children.Add(Parrafo(T.Mal_VanTambien, color: "texto-suave"));

        var ultima = _almacen.Actuales.General.ViaDeEnvio;
        if (ultima == ViaDeEnvio.Correo && !_acciones.Salidas.HayCorreo()) ultima = ViaDeEnvio.Gmail;
        var vias = Mandos([.. Correos.Select(v => Boton(v == ultima && !_enviado ? Botones.Primario(Envio.Nombre(v)) : Botones.DeCaja(Envio.Nombre(v)), v.ToString(), b => Elegir(v, b)))]);
        var con = new Pila { Children = { Parrafo(T.Mal_EnviarCon, "ficha", "texto-suave"), vias } };
        _cuerpo.Children.Add(con.ConMedida(Pila.HuecoProperty, "espaciado-2"));
        AutomationProperties.SetName(vias, T.Mal_EnviarCon);

        if (_dice is { } d) _cuerpo.Children.Add(Aviso(d));
        if (_enviado)
        {
            var tras = new List<BotonPixel> { Boton(Botones.Primario(T.Mal_Listo), "listo", _ => Cerrar()) };
            if (_repetible) tras.Insert(0, Boton(Botones.DeCaja(T.Mal_CopiarOtraVez), "repetir", b => _ = CopiarOtraVezAsync(b)));
            _cuerpo.Children.Add(Mandos(tras));
        }

        var otras = new List<BotonPixel> { Boton(Botones.Enlace(T.Mal_Copiar), "copiar", b => _ = CopiarTextoAsync(b)) };
        if (carpeta is not null) otras.Add(Boton(Botones.Enlace(T.Mal_AbrirLaCarpeta), "carpeta", _ => AbrirCarpeta(carpeta)));
        otras.Add(Boton(Botones.Enlace(Envio.Nombre(ViaDeEnvio.GitHub)), ViaDeEnvio.GitHub.ToString(), b => Elegir(ViaDeEnvio.GitHub, b)));
        otras.Add(Boton(Botones.Enlace(T.Mal_EmpezarDeNuevo), "nuevo", _ =>
        {
            Reiniciar();
            Mostrar();
        }));
        // Su texto, a la altura del de arriba: se quita el relleno de un enlace.
        _cuerpo.Children.Add(Mandos(otras).Margen("espaciado-2", negativo: true));
    }

    private static BotonPixel Boton(BotonPixel b, string clave, Action<BotonPixel> hacer)
    {
        b.Tag = clave;
        b.Click += (_, _) => hacer(b);
        return b;
    }

    // Una fila para el teclado; en pantalla, bajan de línea si no caben.
    private WrapPanel Mandos(IReadOnlyList<BotonPixel> botones)
    {
        var fila = new WrapPanel();
        foreach (var b in botones)
        {
            b.Margen(null, null, "espaciado-3", "espaciado-2");
            fila.Children.Add(b);
        }
        _filas.Add(botones);
        return fila.Margen(null, null, null, "espaciado-2", negativo: true);
    }

    private static TextBlock Parrafo(string texto, string fuente = "texto", string? color = null)
    {
        var p = Recursos.Texto(texto, fuente, color, recortar: false);
        p.TextWrapping = TextWrapping.Wrap;
        return p;
    }

    private static Fila Aviso((string Texto, bool Alerta) d)
    {
        var t = Parrafo(d.Texto);
        AutomationProperties.SetLiveSetting(t, d.Alerta ? AutomationLiveSetting.Assertive : AutomationLiveSetting.Polite);
        Fila.SetEncoger(t, true);
        var fila = new Fila { Children = { new GlifoPixel(d.Alerta ? "atencion" : "terminado"), t } };
        return fila.ConMedida(Fila.HuecoProperty, "indicador-hueco").Tinta(d.Alerta ? "uso-ambar-texto" : "texto");
    }

    private void AlPulsarTecla(object sender, KeyEventArgs e)
    {
        if (Keyboard.Modifiers != ModifierKeys.None || Keyboard.FocusedElement is not DependencyObject foco) return;
        // En un texto, las flechas son suyas; se sale por arriba y por abajo.
        if (foco is CampoPixel campo && !(e.Key == Key.Up && Linea(campo) == 0 || e.Key == Key.Down && Linea(campo) == campo.LineCount - 1)) return;
        Navegacion.Mover(e, _filas, foco);

        static int Linea(CampoPixel c) => c.GetLineIndexFromCharacterIndex(c.CaretIndex);
    }
}

/// <summary>
/// «La incidencia es pública»: antes de abrir GitHub, que se lee sin ser de nadie. El foco empieza en «Cancelar»; Esc o un clic
/// fuera también cancelan.
/// </summary>
internal sealed class CajaDeGitHub() : CajaFlotante(T.Mal_EsPublica, alerta: true)
{
    public static CajaDeGitHub Abrir(IAnfitrionDelPanel anfitrion, FrameworkElement ancla, Action seguir)
    {
        var caja = Montar(anfitrion, ancla, new CajaDeGitHub());
        caja.Caja.Children.Add(caja.Titulo(T.Mal_EsPublica, "atencion"));
        caja.Caja.Children.Add(Parrafo(T.Mal_EsPublicaTexto));
        var si = Botones.DeCaja(T.Mal_SeguirEnGitHub);
        var no = Botones.Primario(T.Comun_Cancelar);
        si.Click += (_, _) =>
        {
            caja.Cerrar();
            seguir();
        };
        no.Click += (_, _) => caja.Cerrar();
        caja.Caja.Children.Add(FilaDeBotones(si, no));
        caja.Enfocar(no);
        return caja;
    }
}
