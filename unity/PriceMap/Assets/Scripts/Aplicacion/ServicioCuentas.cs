using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using PriceMap.Dominio;

namespace PriceMap.Aplicacion
{
    /// <summary>Cómo está a la vista la entrada en la cuenta (historia 3.3).</summary>
    public enum EntradaCuenta
    {
        Cerrada,
        /// <summary>Hoja sobre lo que hubiera: desde el avatar o una acción que exige cuenta.</summary>
        Hoja,
        /// <summary>A pantalla completa, una sola vez, tras la bienvenida.</summary>
        Completa,
    }

    /// <summary>Qué se ve de la entrada abierta: los botones o un formulario del correo (historia 3.3, parte 2).</summary>
    public enum PasoCuenta
    {
        /// <summary>Google, «Con correo» y «Ahora no».</summary>
        Botones,
        Crear,
        Entrar,
        /// <summary>«He olvidado la contraseña».</summary>
        Olvidada,
    }

    /// <summary>
    /// Cuenta del usuario (historia 3.3): quién ha entrado y la entrada (hoja o pantalla completa), que siempre se puede
    /// cerrar sin cuenta. ExigirCuenta la abre para una acción y sigue con ella al entrar. La UI enseña su estado y le manda
    /// lo que se pulsa. Los datos del usuario nunca van al registro; el correo y la contraseña que se escriben tampoco se
    /// guardan aquí: solo pasan a ICuentas.
    /// </summary>
    public class ServicioCuentas
    {
        /// <summary>Preferencia: la pantalla completa ya se ha ofrecido («1»).</summary>
        public const string ClaveOfrecida = "cuenta.ofrecida";

        /// <summary>Lo que se espera a que el servidor acabe de prepararse al pedir entrar.</summary>
        public static readonly TimeSpan EsperaServidor = TimeSpan.FromSeconds(10);

        /// <summary>Lo que debe medir al menos la contraseña al crear la cuenta.</summary>
        public const int ContrasenaMinima = 8;

        readonly ICuentas cuentas;
        readonly IServidor servidor;
        readonly IPreferencias preferencias;
        readonly Func<TimeSpan, CancellationToken, Task> esperar;
        readonly IAlmacen almacen;
        public IAlmacen Almacen => almacen;
        public ServicioFavoritos Favoritos { get; internal set; }
        public ServicioVisitas Visitas { get; internal set; }
        public ServicioAportes Aportes { get; internal set; }
        /// <summary>«Tu actividad» del cliente (historia 6.1); null hasta que lo cree Arranque.</summary>
        public ServicioActividad Actividad { get; internal set; }
        /// <summary>Monedas, XP y nivel de la sesión (historia 4.11); null hasta que lo cree Arranque.</summary>
        public ServicioProgreso Progreso { get; internal set; }
        /// <summary>Avisos de que un precio está mal (historia 7.1); null hasta que lo cree Arranque.</summary>
        public ServicioAvisos Avisos { get; internal set; }
        /// <summary>Lugares vigilados, «Avísame si cambia» (historia 7.3); null hasta que lo cree Arranque.</summary>
        public ServicioVigilancia Vigilancia { get; internal set; }
        /// <summary>Plan de tarde (9.1); lo crea Arranque.</summary>
        public ServicioPlan Plan { get; internal set; }
        public ServicioNegocio Negocio { get; internal set; }
        /// <summary>Preferencias del móvil (el panel del negocio guarda ahí el último local abierto, historia 8.5).</summary>
        public IPreferencias Preferencias => preferencias;
        /// <summary>Alta de un local nuevo (historia 8.2); lo enlaza el propio servicio.</summary>
        public ServicioAltas Altas { get; internal set; }
        /// <summary>Declaraciones de precios del negocio (historia 8.3); lo enlaza el propio servicio.</summary>
        public ServicioDeclaraciones Declaraciones { get; internal set; }
        /// <summary>Ofertas del negocio (historia 8.4); lo enlaza el propio servicio.</summary>
        public ServicioOfertas Ofertas { get; internal set; }
        /// <summary>Los ajustes del móvil tal como van a la nube (ServicioAjustesNube, historia 3.6); null si no viajan.</summary>
        internal Func<IReadOnlyDictionary<string, object>> AjustesDelMovil { get; set; }
        /// <summary>Ya hay un ServicioAjustesNube sobre estas cuentas.</summary>
        public bool ConAjustesNube => AjustesDelMovil != null;
        readonly Action<string> registrar;
        readonly IDescargaFotos fotos;
        CancellationTokenSource peticion; // la de entrar en curso; null si no hay ninguna
        CancellationTokenSource borrado;  // el borrado de la cuenta en curso; null si no hay ninguno
        bool sinVuelta;                   // el borrado ya ha empezado a borrar: no se cancela
        string fotoDe;                    // «uid foto» de la foto ya pedida en esta sesión; null sin foto que pedir
        CancellationTokenSource pidiendoFoto;
        Action pendiente;                 // la acción que espera a que se entre; null si ninguna
        Action esperaTipo;                // la acción que, ya con sesión, espera a que haya tipo; null si ninguna
        IDisposable escucha;              // la del documento del usuario; null sin sesión o sin almacén
        string uidEscuchado;              // de quién es la escucha (null sin sesión)
        bool lecturaFallida;              // la escucha de esta sesión ha fallado: el tipo no llegará

        /// <param name="servidor">Se espera a que esté Listo para entrar; null: no hay que esperar a nadie (cuentas falsas).</param>
        /// <param name="esperar">Espera cancelable (en la app, Task.Delay).</param>
        /// <param name="almacen">
        /// Donde está «usuarios/&lt;uid&gt;» con el tipo de cuenta (historia 3.4). Null: no se sigue el tipo (Tipo siempre null,
        /// nunca Eligiendo) y las acciones que exigen cuenta siguen al entrar, como antes.
        /// </param>
        /// <param name="registrar">Avisos para el registro (solo códigos, nunca el uid); null: ninguno.</param>
        /// <param name="fotos">Descarga la foto de la cuenta (historia 3.5); null: el avatar, siempre con la inicial.</param>
        public ServicioCuentas(ICuentas cuentas, IServidor servidor, IPreferencias preferencias, Func<TimeSpan, CancellationToken, Task> esperar,
            IAlmacen almacen = null, Action<string> registrar = null, IDescargaFotos fotos = null)
        {
            this.cuentas = cuentas ?? throw new ArgumentNullException(nameof(cuentas));
            this.servidor = servidor;
            this.preferencias = preferencias ?? throw new ArgumentNullException(nameof(preferencias));
            this.esperar = esperar ?? throw new ArgumentNullException(nameof(esperar));
            this.almacen = almacen;
            this.registrar = registrar;
            this.fotos = fotos;
            cuentas.Cambiado += AlCambiarSesion;
            SeguirTipo(); // la sesión que ya hubiera
            SeguirFoto();
        }

        /// <summary>Ruta del documento del usuario, con su tipo de cuenta.</summary>
        public static string RutaUsuario(string uid) => "usuarios/" + uid;

        /// <summary>Quién ha entrado; null sin sesión.</summary>
        public UsuarioCuenta Usuario => cuentas.Usuario;

        // Operaciones de correo de Auth para la hoja de reclamar (8.1c).
        public Task<Resultado<bool>> Recargar(CancellationToken ct = default) => cuentas.Recargar(ct);
        public Task<Resultado<bool>> EnviarVerificacion(CancellationToken ct = default) => cuentas.EnviarVerificacion(ct);
        public Task<Resultado<bool>> CambiarCorreo(string nuevo, CancellationToken ct = default) => cuentas.CambiarCorreo(nuevo, ct);

        /// <summary>
        /// Cómo usa la cuenta PriceMap (historia 3.4); null sin sesión o mientras no se sabe (sin leer aún, sin poder leerlo o
        /// sin elegir). En una sesión, una vez sabido no cambia.
        /// </summary>
        public TipoCuenta? Tipo { get; private set; }

        /// <summary>La cuenta es de cliente (monedas, XP, aportes). Falso sin sesión, sin tipo o siendo negocio.</summary>
        public bool EsCliente => Tipo == TipoCuenta.Cliente;

        /// <summary>
        /// Hay que preguntar el tipo: con sesión, el servidor dice que su documento no tiene tipo (la copia del móvil no basta).
        /// Se sale con Elegir o CancelarEleccion.
        /// </summary>
        public bool Eligiendo { get; private set; }

        /// <summary>Ha cambiado Tipo o Eligiendo.</summary>
        public event Action TipoCambiado;

        /// <summary>
        /// Elige el tipo (solo Eligiendo): queda ya puesto y se guarda por campos en «usuarios/&lt;uid&gt;» sin esperar a que el
        /// servidor lo confirme (sin conexión, se queda en la cola). Sigue la acción que esperaba a tener cuenta.
        /// </summary>
        public void Elegir(TipoCuenta tipo)
        {
            if (!Eligiendo || Usuario == null || almacen == null) return;
            Tipo = tipo;
            Eligiendo = false;
            _ = Guardar(RutaUsuario(Usuario.Uid), CamposNuevos(tipo));
            TipoCambiado?.Invoke();
            SeguirConLaAccion();
        }

        // El documento de una cuenta recién creada (las reglas solo dejan crearlo así)
        static Dictionary<string, object> CamposNuevos(TipoCuenta tipo)
        {
            var campos = new Dictionary<string, object>
            {
                ["tipo"] = TiposCuenta.Texto(tipo),
                ["creado"] = HoraServidor.Ahora,
            };
            if (tipo == TipoCuenta.Cliente)
            {
                campos["monedas"] = 0;
                campos["xp"] = 0;
            }
            return campos;
        }

        /// <summary>Atrás en la elección: se cierra la sesión y se sigue sin cuenta; la acción que esperaba no se hace.</summary>
        public void CancelarEleccion()
        {
            if (!Eligiendo) return;
            esperaTipo = null;
            cuentas.Salir();
        }

        public EntradaCuenta Entrada { get; private set; }

        /// <summary>Qué se ve de la entrada: los botones o un formulario del correo. Cerrada, los botones.</summary>
        public PasoCuenta Paso { get; private set; }

        /// <summary>En «He olvidado la contraseña»: el enlace ya se ha pedido (haya o no cuenta con ese correo).</summary>
        public bool Enviado { get; private set; }

        /// <summary>Hay una petición de entrar en curso.</summary>
        public bool Entrando => peticion != null;

        /// <summary>Código de ErroresCuenta del último intento (sigue mientras se reintenta); null si no hay que decir nada.</summary>
        public string Error { get; private set; }

        /// <summary>Fallos que ha habido que decir (para distinguir dos iguales seguidos).</summary>
        public int Fallos { get; private set; }

        /// <summary>Ha cambiado Usuario.</summary>
        public event Action SesionCambiada;
        /// <summary>Ha cambiado Entrada, Paso, Entrando, Enviado o Error.</summary>
        public event Action EntradaCambiada;
        /// <summary>El usuario acaba de entrar (no al recuperar la sesión guardada). La entrada ya está cerrada.</summary>
        public event Action<UsuarioCuenta> HaEntrado;

        /// <summary>Abre la hoja para entrar; con sesión o ya abierta, nada.</summary>
        public void Abrir()
        {
            if (Usuario != null || Entrada != EntradaCuenta.Cerrada) return;
            Entrada = EntradaCuenta.Hoja;
            EntradaCambiada?.Invoke();
        }

        /// <summary>Tras la bienvenida: la pantalla completa, una sola vez. Con sesión no sale.</summary>
        public void Ofrecer()
        {
            if (preferencias.Leer(ClaveOfrecida) == "1") return;
            preferencias.Guardar(ClaveOfrecida, "1"); // ya al salir: cerrada la app con ella delante, tampoco vuelve
            if (Usuario != null || Entrada != EntradaCuenta.Cerrada) return;
            Entrada = EntradaCuenta.Completa;
            EntradaCambiada?.Invoke();
        }

        /// <summary>
        /// Para una acción que necesita cuenta: con sesión la hace ya; sin ella abre la hoja y la hace al entrar. Si se
        /// cierra sin entrar, no se hace. Con almacén, además espera a que la cuenta tenga tipo (historia 3.4); si se cancela
        /// la elección o cambia la sesión, no se hace. Una pendiente a la vez: la nueva sustituye a la anterior.
        /// </summary>
        public void ExigirCuenta(Action alEntrar)
        {
            if (alEntrar == null) throw new ArgumentNullException(nameof(alEntrar));
            if (Usuario != null)
            {
                if (TipoSabido) alEntrar();
                else Aparcar(alEntrar);
                return;
            }
            pendiente = alEntrar;
            Abrir();
        }

        /// <summary>«Ahora no» o atrás: se cierra sin cuenta, y con ella la petición en curso y la acción pendiente.</summary>
        public void AhoraNo()
        {
            if (Entrada != EntradaCuenta.Cerrada) Cerrar(entrado: false);
        }

        /// <summary>
        /// «Con correo» (a Crear), de un formulario a otro o de vuelta a los botones. La petición en curso se cancela y el
        /// error se olvida.
        /// </summary>
        public void IrA(PasoCuenta paso)
        {
            if (Entrada == EntradaCuenta.Cerrada || Paso == paso) return;
            AcabarPeticion();
            Error = null;
            Enviado = false;
            Paso = paso;
            EntradaCambiada?.Invoke();
        }

        /// <summary>Atrás: de un formulario, a los botones; en ellos, «Ahora no».</summary>
        public void Atras()
        {
            if (Paso != PasoCuenta.Botones) IrA(PasoCuenta.Botones);
            else AhoraNo();
        }

        /// <summary>«Continuar con Google» o «Reintentar»: una sola petición a la vez. Al entrar se cierra y sigue la acción pendiente.</summary>
        public Task EntrarConGoogle() => Pedir(PasoCuenta.Botones, cuentas.EntrarConGoogle, Acabar);

        /// <summary>«Crear cuenta», como Google. Con un correo no válido o una contraseña corta, su error sin pedir nada.</summary>
        public Task CrearConCorreo(string correo, string contrasena) =>
            PedirConCorreo(PasoCuenta.Crear, correo,
                (contrasena ?? "").Length < ContrasenaMinima ? ErroresCuenta.ContrasenaDebil : null,
                (c, ct) => cuentas.CrearConCorreo(c, contrasena, ct), Acabar);

        /// <summary>«Entrar», como Google. Con un correo no válido o sin contraseña, su error sin pedir nada.</summary>
        public Task EntrarConCorreo(string correo, string contrasena) =>
            PedirConCorreo(PasoCuenta.Entrar, correo, string.IsNullOrEmpty(contrasena) ? ErroresCuenta.ContrasenaVacia : null,
                (c, ct) => cuentas.EntrarConCorreo(c, contrasena, ct), Acabar);

        /// <summary>«Enviar enlace» o «Enviar otro». Con un correo no válido, su error sin pedir nada.</summary>
        public Task EnviarContrasena(string correo) =>
            PedirConCorreo(PasoCuenta.Olvidada, correo, null, cuentas.EnviarContrasena, _ => Enviado = true);

        /// <summary>Correo con una «@» y un punto dentro del dominio, sin espacios (los de los lados no cuentan).</summary>
        public static bool CorreoValido(string correo)
        {
            string c = (correo ?? "").Trim();
            int arroba = c.IndexOf('@');
            if (arroba <= 0 || arroba != c.LastIndexOf('@')) return false;
            foreach (char letra in c) if (char.IsWhiteSpace(letra)) return false;
            string dominio = c.Substring(arroba + 1);
            return dominio.IndexOf('.') > 0 && dominio[dominio.Length - 1] != '.';
        }

        Task PedirConCorreo<T>(PasoCuenta paso, string correo, string fallo,
            Func<string, CancellationToken, Task<Resultado<T>>> pedir, Action<T> bien)
        {
            if (Entrada == EntradaCuenta.Cerrada || Paso != paso || Entrando) return Task.CompletedTask;
            string limpio = (correo ?? "").Trim();
            if (!CorreoValido(limpio)) fallo = ErroresCuenta.CorreoNoValido;
            if (fallo == null) return Pedir(paso, ct => pedir(limpio, ct), bien);
            Fallar(fallo);
            return Task.CompletedTask;
        }

        void Acabar(UsuarioCuenta usuario) => Cerrar(entrado: true, saludar: usuario);

        void Fallar(string error)
        {
            Error = error;
            Enviado = false;
            Fallos++;
            EntradaCambiada?.Invoke();
        }

        async Task Pedir<T>(PasoCuenta paso, Func<CancellationToken, Task<Resultado<T>>> pedir, Action<T> bien)
        {
            if (Entrada == EntradaCuenta.Cerrada || Paso != paso || Entrando) return;
            var esta = new CancellationTokenSource();
            var ct = esta.Token;
            peticion = esta;
            EntradaCambiada?.Invoke();

            Resultado<T> r;
            try
            {
                if (!await ServidorListo(ct)) r = Resultado<T>.Fallo(ErroresCuenta.NoDisponible);
                else if (Usuario != null) r = default; // al prepararse había una sesión guardada: se cierra abajo
                else r = await pedir(ct);
            }
            catch (OperationCanceledException) { r = Resultado<T>.Fallo(ErroresCuenta.Cancelado); }
            catch (Exception) { r = Resultado<T>.Fallo(ErroresCuenta.Desconocido); }

            if (peticion != esta) return; // cerrada o en otro paso mientras tanto
            if (r.Ok) bien(r.Valor);
            if (peticion != esta) return; // ha entrado: cerrada
            if (Usuario != null) { Cerrar(entrado: true); return; } // la guardada ha llegado mientras tanto: sin saludar
            AcabarPeticion();
            if (!r.Ok && r.Error != ErroresCuenta.Cancelado) { Fallar(r.Error); return; }
            Error = null;
            EntradaCambiada?.Invoke();
        }

        async Task<bool> ServidorListo(CancellationToken ct)
        {
            if (servidor == null) return true;
            if (servidor.Estado != EstadoServidor.Iniciando) return servidor.Estado == EstadoServidor.Listo;
            var preparado = new TaskCompletionSource<bool>();
            void AlCambiar()
            {
                if (servidor.Estado != EstadoServidor.Iniciando) preparado.TrySetResult(true);
            }
            servidor.Cambiado += AlCambiar;
            try { await Task.WhenAny(preparado.Task, esperar(EsperaServidor, ct)); }
            finally { servidor.Cambiado -= AlCambiar; }
            ct.ThrowIfCancellationRequested();
            return servidor.Estado == EstadoServidor.Listo;
        }

        void AlCambiarSesion()
        {
            SeguirTipo();
            SeguirFoto();
            SesionCambiada?.Invoke();
            // La sesión guardada llega con la entrada abierta (el servidor acababa de prepararse): ya no hace falta.
            // Si se está entrando, la cierra Pedir
            if (Usuario != null && Entrada != EntradaCuenta.Cerrada && !Entrando) Cerrar(entrado: true);
        }

        void Cerrar(bool entrado, UsuarioCuenta saludar = null)
        {
            var accion = entrado ? pendiente : null;
            pendiente = null;
            Error = null;
            Enviado = false;
            Paso = PasoCuenta.Botones;
            Entrada = EntradaCuenta.Cerrada;
            AcabarPeticion();
            EntradaCambiada?.Invoke();
            if (saludar != null) HaEntrado?.Invoke(saludar);
            if (accion == null) return;
            if (TipoSabido) accion();
            else Aparcar(accion); // primera vez: tras Elegir
        }

        // Espera al tipo; si la lectura de esta sesión ya ha fallado, el tipo no llegará: se tira
        void Aparcar(Action accion) => esperaTipo = lecturaFallida ? null : accion;

        /// <summary>Se sigue el tipo de cuenta (hay almacén).</summary>
        internal bool SigueTipo => almacen != null;

        // Sin almacén no se sigue el tipo: no hay que esperarlo
        bool TipoSabido => almacen == null || Tipo != null;

        void SeguirConLaAccion()
        {
            var accion = esperaTipo;
            esperaTipo = null;
            accion?.Invoke();
        }

        // Escucha el documento de la sesión de ahora; la de otra sesión se deja, y con ella su tipo y su acción
        void SeguirTipo()
        {
            string uid = Usuario?.Uid;
            if (uid == uidEscuchado) return;
            escucha?.Dispose();
            escucha = null;
            uidEscuchado = uid;
            esperaTipo = null;
            lecturaFallida = false;
            bool habia = Tipo != null || Eligiendo;
            Tipo = null;
            Eligiendo = false;
            if (habia) TipoCambiado?.Invoke();
            if (uid == null || almacen == null || uid != uidEscuchado) return; // (otra sesión ha llegado en el aviso)
            var nueva = almacen.Escuchar(RutaUsuario(uid), r => AlLeerUsuario(uid, r));
            if (uid == uidEscuchado) escucha = nueva;
            else nueva.Dispose();
        }

        void AlLeerUsuario(string uid, Resultado<Documento> r)
        {
            if (uid != uidEscuchado) return; // de una sesión anterior
            if (!r.Ok)
            {
                // Ni tipo ni Eligiendo: la escucha ya no avisa más; la siguiente sesión empieza de nuevo. La acción que
                // esperaba al tipo (y las que lleguen en esta sesión) se tiran
                lecturaFallida = true;
                esperaTipo = null;
                registrar?.Invoke($"PriceMap: no se pudo leer el tipo de cuenta ({r.Error}).");
                return;
            }
            if (Tipo != null) return; // ya sabido (o elegido aquí): no cambia en la sesión

            var documento = r.Valor;
            TipoCuenta? leido = null;
            if (documento.Campos.TryGetValue("tipo", out var valor) && valor != null)
            {
                if (valor is string texto && TiposCuenta.Leer(texto, out var tipo)) leido = tipo;
                else registrar?.Invoke("PriceMap: el tipo de cuenta guardado no se entiende (tipo-desconocido); cuenta como sin tipo.");
            }

            if (leido != null)
            {
                Tipo = leido;
                Eligiendo = false;
                TipoCambiado?.Invoke();
                SeguirConLaAccion();
                return;
            }
            if (documento.DelMovil || Eligiendo || Borrando) return; // al borrar no se vuelve a elegir tipo
            Eligiendo = true;
            TipoCambiado?.Invoke();
        }

        // ───────────────────────── Cerrar sesión y borrar la cuenta (historia 3.5) ─────────────────────────

        /// <summary>Lo que se espera a que el servidor confirme que ha borrado un documento de la cuenta.</summary>
        public static readonly TimeSpan EsperaBorrado = TimeSpan.FromSeconds(20);

        /// <summary>
        /// Los documentos que se borran con la cuenta: «usuarios/&lt;uid&gt;» y los de sus subcolecciones conocidas
        /// (favoritos, vigilados y visitas, incluidos los documentos mal formados). Los favoritos y los vigilados van antes que
        /// el documento del usuario (los borra su dueño); las visitas y el local dado de alta, después (solo se borran sin él).
        /// </summary>
        public static IReadOnlyList<string> DocumentosDe(string uid, IReadOnlyList<string> favoritos = null,
            IReadOnlyList<string> visitas = null, IReadOnlyList<string> vigilados = null, IReadOnlyList<string> locales = null, IReadOnlyList<string> altas = null)
        {
            var rutas = new List<string>();
            if (favoritos != null) foreach (var f in favoritos) rutas.Add(ServicioFavoritos.Coleccion(uid) + "/" + f);
            if (vigilados != null) foreach (var v in vigilados) rutas.Add(ServicioVigilancia.Coleccion(uid) + "/" + v);
            if (locales != null) foreach (var local in locales)
            {
                rutas.Add("propiedad/" + local);
                rutas.Add(ServicioNegocio.Coleccion(uid) + "/" + local);
            }
            rutas.Add(RutaUsuario(uid));
            if (visitas != null) foreach (var v in visitas) rutas.Add(ServicioVisitas.Coleccion(uid) + "/" + v);
            // El local dado de alta (historia 8.2): solo se borra sin «usuarios/<uid>», como las visitas
            if (altas != null) rutas.AddRange(altas);
            return rutas;
        }

        /// <summary>Hay un borrado de la cuenta en curso (confirmando o borrando).</summary>
        public bool Borrando => borrado != null;

        /// <summary>Código de ErroresCuenta del último intento de borrar; null si no hay que decir nada.</summary>
        public string ErrorBorrado { get; private set; }

        /// <summary>Fallos al borrar que ha habido que decir (para distinguir dos iguales seguidos).</summary>
        public int FallosBorrado { get; private set; }

        /// <summary>Ha cambiado Borrando o ErrorBorrado.</summary>
        public event Action BorradoCambiado;

        /// <summary>La cuenta se ha borrado y ya no hay sesión.</summary>
        public event Action CuentaBorrada;

        /// <summary>
        /// «Cerrar sesión»: se sigue sin cuenta y se quita la copia del móvil de los datos de la nube; si eso falla, la sesión
        /// queda cerrada igualmente. Sin sesión o borrando, nada.
        /// </summary>
        public void CerrarSesion()
        {
            if (Usuario == null || Borrando) return;
            cuentas.Salir();
            if (Usuario != null) return; // no se ha podido salir: la sesión y su escucha siguen, la copia también
            _ = OlvidarCopia();
        }

        /// <summary>
        /// «Borrar mi cuenta»: confirma con la cuenta (Google: elegirla; correo: esa contraseña), borra sus documentos y luego
        /// la cuenta, y se sigue sin cuenta. Si la confirmación falla o se cancela, no se ha borrado nada. Una vez empieza a
        /// borrar llega hasta el final. Un borrado a la vez; sin sesión, nada.
        /// </summary>
        public async Task BorrarCuenta(string contrasena)
        {
            var usuario = Usuario;
            if (usuario == null || Borrando) return;
            if (!usuario.ConGoogle && string.IsNullOrEmpty(contrasena)) { FallarBorrado(ErroresCuenta.ContrasenaVacia); return; }
            var esta = new CancellationTokenSource();
            borrado = esta;
            sinVuelta = false;
            ErrorBorrado = null;
            BorradoCambiado?.Invoke();

            string error;
            try { error = await Borrar(usuario, usuario.ConGoogle ? null : contrasena, esta.Token); }
            catch (OperationCanceledException) { error = ErroresCuenta.Cancelado; }
            catch (Exception) { error = ErroresCuenta.Desconocido; }
            borrado = null; // sin Dispose: puede acabar dentro de su propio Cancel (CancelarBorrado)
            sinVuelta = false;

            if (error == null)
            {
                ErrorBorrado = null;
                BorradoCambiado?.Invoke();
                _ = OlvidarCopia();
                CuentaBorrada?.Invoke();
                return;
            }
            if (error == ErroresCuenta.Cancelado)
            {
                ErrorBorrado = null;
                BorradoCambiado?.Invoke();
                return;
            }
            registrar?.Invoke($"PriceMap: no se pudo borrar la cuenta ({error}).");
            FallarBorrado(error);
        }

        /// <summary>
        /// Sale del paso de borrar: cancela la confirmación en curso (si aún no ha empezado a borrar) y olvida el error.
        /// </summary>
        public void CancelarBorrado()
        {
            if (Borrando)
            {
                if (!sinVuelta) borrado.Cancel();
                return;
            }
            if (ErrorBorrado == null) return;
            ErrorBorrado = null;
            BorradoCambiado?.Invoke();
        }

        /// <summary>Ya no se puede cancelar: ha empezado a borrar.</summary>
        public bool BorradoSinVuelta => Borrando && sinVuelta;

        // null si ha ido bien; si no, el código
        async Task<string> Borrar(UsuarioCuenta usuario, string contrasena, CancellationToken ct)
        {
            // 1. Confirmar: si falla o se cancela, no se ha borrado nada
            var confirmada = await cuentas.Confirmar(contrasena, ct);
            if (!confirmada.Ok) return Codigo(confirmada.Error);
            if (ct.IsCancellationRequested || Usuario?.Uid != usuario.Uid) return ErroresCuenta.Cancelado;
            if (Favoritos != null)
            {
                var lectura = await ConPlazo(Favoritos.EsperarLectura());
                if (!lectura.Ok) return DeServidor(lectura.Error);
                if (ct.IsCancellationRequested || Usuario?.Uid != usuario.Uid) return ErroresCuenta.Cancelado;
            }
            // Solo un cliente tiene vigilados (un negocio no los lee)
            if (Vigilancia != null && EsCliente)
            {
                var lectura = await ConPlazo(Vigilancia.EsperarLectura());
                if (ct.IsCancellationRequested || Usuario?.Uid != usuario.Uid) return ErroresCuenta.Cancelado;
                if (!lectura.Ok) return DeServidor(lectura.Error);
            }
            if (Negocio != null && Tipo == TipoCuenta.Negocio)
            {
                var lectura = await ConPlazo(Negocio.EsperarLectura());
                if (ct.IsCancellationRequested || Usuario?.Uid != usuario.Uid) return ErroresCuenta.Cancelado;
                if (!lectura.Ok) return DeServidor(lectura.Error);
            }
            if (Altas != null && Tipo == TipoCuenta.Negocio)
            {
                var lectura = await ConPlazo(Altas.EsperarLectura());
                if (ct.IsCancellationRequested || Usuario?.Uid != usuario.Uid) return ErroresCuenta.Cancelado;
                if (!lectura.Ok) return DeServidor(lectura.Error);
            }
            if (Visitas != null)
            {
                var lectura = await ConPlazo(Visitas.EsperarLectura());
                if (ct.IsCancellationRequested || Usuario?.Uid != usuario.Uid) return ErroresCuenta.Cancelado;
                if (!lectura.Ok) return DeServidor(lectura.Error);
            }
            sinVuelta = true;
            var tipo = Tipo; // para devolverle su documento si la cuenta no llega a borrarse
            bool usuarioBorrado = false, restaurar = false, cuentaBorrada = false;
            try
            {
                // 2. Sus documentos, antes que la cuenta: sin ella, las reglas ya no dejarían borrarlos
                if (almacen != null)
                    foreach (var ruta in DocumentosDe(usuario.Uid, Favoritos?.Documentos, Visitas?.Documentos, Vigilancia?.Documentos, Negocio?.Documentos, Altas?.Documentos))
                    {
                        if (Usuario?.Uid != usuario.Uid) return ErroresCuenta.Cancelado;
                        var r = await ConPlazo(almacen.Borrar(ruta));
                        if (r.Ok) { if (ruta == RutaUsuario(usuario.Uid)) usuarioBorrado = true; continue; }
                        // Sin conexión el borrado puede seguir en la cola de Firestore y llegar después
                        if (r.Error == ErroresServidor.SinConexion) restaurar = true;
                        return DeServidor(r.Error);
                    }
                // 3. La cuenta, si sigue siendo la misma sesión
                if (Usuario?.Uid != usuario.Uid)
                {
                    return ErroresCuenta.Cancelado;
                }
                var b = await cuentas.Borrar(CancellationToken.None);
                if (b.Ok) { cuentaBorrada = true; return null; }
                restaurar = true;
                return Codigo(b.Error);
            }
            finally
            {
                if (!cuentaBorrada && (usuarioBorrado || restaurar)) Restaurar(usuario.Uid, tipo);
            }
        }

        // La cuenta sigue viva sin su documento: se vuelve a escribir con su tipo (en la cola, detrás del borrado), para que
        // no se le pregunte el tipo otra vez, y con los ajustes del móvil (historia 3.6). Si el documento aún existe, las
        // reglas lo rechazan y solo se registra
        void Restaurar(string uid, TipoCuenta? tipo)
        {
            if (almacen == null || tipo == null) return;
            var campos = CamposNuevos(tipo.Value);
            var ajustes = AjustesDelMovil?.Invoke();
            if (ajustes != null && ajustes.Count > 0) campos["ajustes"] = ajustes;
            _ = Guardar(RutaUsuario(uid), campos);
        }

        // Sin conexión Firestore lo deja en la cola y no acaba: pasado el plazo, como sin conexión
        async Task<Resultado<bool>> ConPlazo(Task<Resultado<bool>> tarea)
        {
            if (tarea.IsCompleted) return await tarea;
            using var fin = new CancellationTokenSource();
            var plazo = esperar(EsperaBorrado, fin.Token);
            var primera = await Task.WhenAny(tarea, plazo);
            fin.Cancel();
            return primera == tarea ? await tarea : Resultado<bool>.Fallo(ErroresServidor.SinConexion);
        }

        static string Codigo(string error) => string.IsNullOrEmpty(error) ? ErroresCuenta.Desconocido : error;

        static string DeServidor(string error) =>
            error == ErroresServidor.SinConexion ? ErroresCuenta.SinConexion
            : error == ErroresServidor.NoDisponible ? ErroresCuenta.NoDisponible
            : ErroresCuenta.Desconocido;

        void FallarBorrado(string error)
        {
            ErrorBorrado = error;
            FallosBorrado++;
            BorradoCambiado?.Invoke();
        }

        async Task OlvidarCopia()
        {
            if (almacen == null) return;
            Resultado<bool> r;
            try { r = await almacen.OlvidarCopia(); }
            catch (Exception) { r = Resultado<bool>.Fallo(ErroresServidor.Desconocido); }
            if (!r.Ok) registrar?.Invoke($"PriceMap: no se pudo quitar la copia del móvil ({r.Error}); la sesión queda cerrada.");
        }

        // ───────────────────────── La foto de la cuenta (historia 3.5) ─────────────────────────

        /// <summary>
        /// La foto de la cuenta (los bytes de la imagen), en memoria y pedida una vez por sesión; null sin sesión, sin foto,
        /// mientras llega o si no se ha podido descargar (entonces, la inicial).
        /// </summary>
        public byte[] Foto { get; private set; }

        /// <summary>Ha cambiado Foto.</summary>
        public event Action FotoCambiada;

        void SeguirFoto()
        {
            var usuario = Usuario;
            string clave = usuario?.Foto == null || fotos == null ? null : usuario.Uid + " " + usuario.Foto;
            if (clave == fotoDe) return;
            pidiendoFoto?.Cancel();
            pidiendoFoto = null;
            fotoDe = clave;
            bool habia = Foto != null;
            Foto = null;
            if (habia) FotoCambiada?.Invoke();
            if (clave != null) _ = PedirFoto(clave, usuario.Foto);
        }

        async Task PedirFoto(string clave, string url)
        {
            var esta = new CancellationTokenSource();
            pidiendoFoto = esta;
            Resultado<byte[]> r;
            try { r = await fotos.Descargar(url, esta.Token); }
            catch (OperationCanceledException) { return; }
            catch (Exception) { r = Resultado<byte[]>.Fallo(ErroresCuenta.Desconocido); }
            if (fotoDe != clave || esta.IsCancellationRequested) return; // otra sesión
            pidiendoFoto = null;
            if (!r.Ok || r.Valor == null || r.Valor.Length == 0)
            {
                registrar?.Invoke($"PriceMap: no se pudo descargar la foto de la cuenta ({(r.Ok ? "vacía" : r.Error)}); queda la inicial.");
                return;
            }
            Foto = r.Valor;
            FotoCambiada?.Invoke();
        }

        async Task Guardar(string ruta, IReadOnlyDictionary<string, object> campos)
        {
            Resultado<bool> r;
            try { r = await almacen.Escribir(ruta, campos); }
            catch (Exception) { r = Resultado<bool>.Fallo(ErroresServidor.Desconocido); }
            if (!r.Ok) registrar?.Invoke($"PriceMap: no se pudo guardar el tipo de cuenta ({r.Error}).");
        }

        void AcabarPeticion()
        {
            var acabada = peticion;
            peticion = null;
            acabada?.Cancel(); // también suelta la espera al servidor
            acabada?.Dispose();
        }
    }
}
