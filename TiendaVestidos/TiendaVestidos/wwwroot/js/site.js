// Brillo de Gala: botón de modo claro/oscuro y botón para ver la contraseña.
// El tema inicial lo pone _Tema.cshtml en el <head> (antes de pintar, para que no parpadee).
(function () {
    var raiz = document.documentElement;

    function aplicar(tema) {
        raiz.setAttribute("data-tema", tema);
        raiz.setAttribute("data-bs-theme", tema === "oscuro" ? "dark" : "light");
        document.querySelectorAll("[data-cambiar-tema]").forEach(function (b) {
            b.setAttribute("aria-label", tema === "oscuro" ? "Cambiar a modo claro" : "Cambiar a modo oscuro");
            b.setAttribute("title", tema === "oscuro" ? "Modo claro" : "Modo oscuro");
        });
    }

    aplicar(raiz.getAttribute("data-tema") || "claro");

    document.addEventListener("click", function (e) {
        var boton = e.target.closest("[data-cambiar-tema]");
        if (boton) {
            var nuevo = raiz.getAttribute("data-tema") === "oscuro" ? "claro" : "oscuro";
            try { localStorage.setItem("tema", nuevo); } catch (_) { }
            aplicar(nuevo);
            return;
        }
        var ver = e.target.closest("[data-ver-clave]");
        if (ver) {
            var campo = document.getElementById(ver.getAttribute("data-ver-clave"));
            if (!campo) return;
            var oculto = campo.type === "password";
            campo.type = oculto ? "text" : "password";
            ver.setAttribute("aria-pressed", oculto ? "true" : "false");
            ver.setAttribute("aria-label", oculto ? "Ocultar contraseña" : "Mostrar contraseña");
        }
    });

    // Ficha del cliente en una ventana: al tocar una fila o el nombre se carga la ficha sin cambiar de página.
    // Sin JavaScript, el enlace del nombre abre la página de la ficha como siempre.
    var modal = document.getElementById("modalFicha");
    if (modal && window.bootstrap) {
        var ventana = bootstrap.Modal.getOrCreateInstance(modal);
        var contenido = modal.querySelector("[data-ficha-contenido]");
        var atras = modal.querySelector("[data-ficha-atras]");
        var pila = [], actual = null;

        function cargar(url) {
            actual = url;
            atras.hidden = pila.length === 0;
            contenido.innerHTML = '<div class="modal-body ficha-cargando">Cargando…</div>';
            fetch(url, { headers: { "X-Ficha": "1" } })
                .then(function (r) { if (!r.ok) throw r; return r.text(); })
                .then(function (html) { contenido.innerHTML = html; })
                .catch(function () {
                    contenido.innerHTML = '<div class="modal-body ficha-cargando">No se pudo abrir la ficha. Cierre esta ventana e intente de nuevo.</div>';
                });
        }

        document.addEventListener("click", function (e) {
            var origen = e.target.closest("[data-ficha]");
            if (!origen || e.ctrlKey || e.metaKey || e.shiftKey) return;
            if (origen.tagName === "TR" && e.target.closest("a, button")) return;
            e.preventDefault();
            var dentro = modal.contains(origen);
            if (dentro && actual) pila.push(actual); else pila = [];
            cargar(origen.getAttribute("data-ficha"));
            if (!dentro) ventana.show();
        });
        // Formularios de consulta dentro de la ventana (p. ej., cambiar las fechas del vestido): recargan la ficha.
        modal.addEventListener("submit", function (e) {
            var form = e.target.closest("form[data-ficha-form]");
            if (!form) return;
            e.preventDefault();
            cargar(form.action + "?" + new URLSearchParams(new FormData(form)).toString());
        });
        modal.addEventListener("change", function (e) {
            var form = e.target.closest("form[data-ficha-form]");
            if (form && form.checkValidity()) form.requestSubmit();
        });
        atras.addEventListener("click", function () { if (pila.length) cargar(pila.pop()); });
        modal.addEventListener("hidden.bs.modal", function () { pila = []; actual = null; });
    }

    // Nombre de usuario del personal: el campo es libre; debajo se muestra una sugerencia libre (sin repetir)
    // armada con el nombre, que se usa con un toque.
    document.querySelectorAll("[data-sugerir-usuario]").forEach(function (usuario) {
        var nombres = document.querySelector(usuario.dataset.nombres);
        var apellidos = document.querySelector(usuario.dataset.apellidos);
        var caja = usuario.parentElement.querySelector("[data-sugerencia]");
        if (!nombres || !apellidos || !caja) return;
        var texto = caja.querySelector("[data-sugerencia-texto]"), espera;
        usuario.sugerir = function () {
            clearTimeout(espera);
            espera = setTimeout(function () {
                if (!nombres.value.trim() || !apellidos.value.trim()) { caja.hidden = true; return; }
                var url = "/Cuenta/SugerirUsuario?nombres=" + encodeURIComponent(nombres.value) + "&apellidos=" + encodeURIComponent(apellidos.value);
                fetch(url).then(function (r) { return r.ok ? r.json() : null; }).then(function (d) {
                    if (!d || !d.usuario) return;
                    texto.textContent = d.usuario;
                    caja.hidden = usuario.value === d.usuario;
                }).catch(function () { });
            }, 300);
        };
        caja.querySelector("[data-usar-sugerencia]").addEventListener("click", function () {
            usuario.value = texto.textContent; caja.hidden = true; usuario.focus();
        });
        usuario.addEventListener("input", function () { caja.hidden = !texto.textContent || usuario.value === texto.textContent; });
        nombres.addEventListener("input", usuario.sugerir);
        apellidos.addEventListener("input", usuario.sugerir);
        usuario.sugerir();
    });

    // Formulario de empleado: si va a entrar al sistema, mostrar el usuario.
    var acceso = document.querySelector("[data-acceso]");
    if (acceso && acceso.querySelector("[data-acceso-campos]")) {
        var campos = acceso.querySelector("[data-acceso-campos]");
        var usuarioAcceso = acceso.querySelector("[data-acceso-usuario]");
        acceso.addEventListener("change", function (e) {
            if (e.target.name !== "Acceso.Rol") return;
            campos.hidden = e.target.value === "";
            if (!campos.hidden) { if (usuarioAcceso.sugerir) usuarioAcceso.sugerir(); usuarioAcceso.focus(); }
        });
    }

    // Pago: el N.º de transacción solo se pide si no es en efectivo.
    var metodo = document.querySelector("[data-metodo-pago]");
    var referencia = document.querySelector("[data-referencia]");
    if (metodo && referencia) {
        var mostrar = function () { referencia.hidden = metodo.value === "EFECTIVO"; };
        metodo.addEventListener("change", mostrar);
        mostrar();
    }

    // Cambiar contraseña: requisitos que se marcan en vivo y un medidor de qué tan segura es.
    var formClave = document.querySelector("[data-clave-form]");
    if (formClave) {
        var actual = formClave.querySelector("#Actual");
        var nueva = formClave.querySelector("[data-clave-nueva]");
        var repetida = formClave.querySelector("[data-clave-repetida]");
        var fuerza = formClave.querySelector("[data-clave-fuerza]");
        var marcar = function (req, ok) { var li = formClave.querySelector('[data-req="' + req + '"]'); if (li) li.classList.toggle("ok", ok); };
        var revisar = function () {
            var n = nueva.value;
            marcar("largo", n.length >= 8);
            marcar("distinta", n.length > 0 && n !== actual.value);
            marcar("iguales", n.length > 0 && n === repetida.value);
            fuerza.hidden = n.length === 0;
            var puntos = (n.length >= 8 ? 1 : 0) + (n.length >= 12 ? 1 : 0) + (/[a-záéíóúñ]/i.test(n) && /\d/.test(n) ? 1 : 0) + (/[^a-z0-9áéíóúñ]/i.test(n) || (/[a-z]/.test(n) && /[A-Z]/.test(n)) ? 1 : 0);
            var niveles = [["Muy corta", "15%", "var(--peligro, #b42318)"], ["Débil", "35%", "var(--peligro, #b42318)"], ["Aceptable", "60%", "var(--oro)"], ["Buena", "80%", "var(--ok)"], ["Muy buena", "100%", "var(--ok)"]];
            var nivel = n.length < 8 ? niveles[0] : niveles[Math.min(puntos, 4)];
            fuerza.style.setProperty("--nivel", nivel[1]);
            fuerza.style.setProperty("--color-nivel", nivel[2]);
            fuerza.querySelector(".texto").textContent = nivel[0];
        };
        [actual, nueva, repetida].forEach(function (c) { c.addEventListener("input", revisar); });
        revisar();
    }

    // ===== Fotos: recortador, subida y arrastrar y soltar =====
    var PROPORCION_FOTO = 4 / 5;   // ancho / alto: la forma de la tarjeta del vestido
    var LADO_MAXIMO = 1400;        // la foto final no pasa de 1400 px en su lado mayor

    // Ventana para recortar: la foto se mueve arrastrándola, se acerca con la barra (o la ruedita) y se gira.
    // abrirRecorte(origen, listo): origen es un archivo o una dirección; listo(archivo) recibe la foto recortada.
    var recorte = null;
    function armarRecorte() {
        if (recorte) return recorte;
        var div = document.createElement("div");
        div.className = "modal fade";
        div.tabIndex = -1;
        div.setAttribute("aria-labelledby", "recorteTitulo");
        div.innerHTML =
            '<div class="modal-dialog modal-dialog-centered recorte-dialogo"><div class="modal-content">' +
            '<div class="modal-header"><h2 class="modal-title h5" id="recorteTitulo">Ajustar la foto</h2>' +
            '<button type="button" class="btn-close" data-bs-dismiss="modal" aria-label="Cerrar"></button></div>' +
            '<div class="modal-body">' +
            '<p class="recorte-ayuda">Arrastre la foto para moverla y use la barra para acercarla. Lo que queda dentro del marco es lo que se guarda.</p>' +
            '<div class="recorte-marco" tabindex="0" role="application" aria-label="Foto para recortar. Use las flechas para moverla y + o − para acercarla."><canvas></canvas></div>' +
            '<div class="recorte-controles">' +
            '<button type="button" class="btn-icono" data-recorte-menos aria-label="Alejar">−</button>' +
            '<input type="range" class="form-range" min="1" max="4" step="0.01" value="1" aria-label="Acercar o alejar" data-recorte-zoom>' +
            '<button type="button" class="btn-icono" data-recorte-mas aria-label="Acercar">+</button>' +
            '<button type="button" class="btn btn-outline-secondary btn-sm" data-recorte-girar>Girar</button>' +
            '</div></div>' +
            '<div class="modal-footer"><button type="button" class="btn btn-outline-secondary" data-bs-dismiss="modal">Cancelar</button>' +
            '<button type="button" class="btn btn-primary" data-recorte-usar>Usar esta foto</button></div>' +
            '</div></div>';
        document.body.appendChild(div);
        var marco = div.querySelector(".recorte-marco"), lienzo = marco.querySelector("canvas"), zoom = div.querySelector("[data-recorte-zoom]");
        var st = { img: null, giro: 0, z: 1, x: 0, y: 0, W: 0, H: 0, listo: null, aceptado: false };
        var dims = function () { var a = st.img.naturalWidth, b = st.img.naturalHeight; return st.giro % 2 ? [b, a] : [a, b]; };
        var escalaBase = function () { var d = dims(); return Math.max(st.W / d[0], st.H / d[1]); };
        var escala = function () { return escalaBase() * st.z; };
        var limitar = function () {
            var d = dims(), s = escala();
            st.x = Math.min(0, Math.max(st.W - d[0] * s, st.x));
            st.y = Math.min(0, Math.max(st.H - d[1] * s, st.y));
        };
        var pintar = function (ctx, W, H) {
            var d = dims();
            ctx.save();
            ctx.fillStyle = "#fff"; ctx.fillRect(0, 0, W, H);
            ctx.scale(W / st.W, H / st.H);
            ctx.translate(st.x, st.y);
            ctx.scale(escala(), escala());
            ctx.translate(d[0] / 2, d[1] / 2);
            ctx.rotate(st.giro * Math.PI / 2);
            ctx.drawImage(st.img, -st.img.naturalWidth / 2, -st.img.naturalHeight / 2);
            ctx.restore();
        };
        var dibujar = function () {
            if (!st.img) return;
            var dpr = window.devicePixelRatio || 1;
            lienzo.width = Math.round(st.W * dpr); lienzo.height = Math.round(st.H * dpr);
            pintar(lienzo.getContext("2d"), lienzo.width, lienzo.height);
        };
        var acercar = function (z) {
            z = Math.min(4, Math.max(1, z));
            var s0 = escala(), cx = (st.W / 2 - st.x) / s0, cy = (st.H / 2 - st.y) / s0;
            st.z = z; zoom.value = z;
            var s1 = escala();
            st.x = st.W / 2 - cx * s1; st.y = st.H / 2 - cy * s1;
            limitar(); dibujar();
        };
        var centrar = function () {
            var d = dims(), s = escala();
            st.x = (st.W - d[0] * s) / 2; st.y = (st.H - d[1] * s) / 2;
            limitar(); dibujar();
        };
        zoom.addEventListener("input", function () { acercar(parseFloat(zoom.value)); });
        div.querySelector("[data-recorte-mas]").addEventListener("click", function () { acercar(st.z + 0.25); });
        div.querySelector("[data-recorte-menos]").addEventListener("click", function () { acercar(st.z - 0.25); });
        div.querySelector("[data-recorte-girar]").addEventListener("click", function () { st.giro = (st.giro + 1) % 4; st.z = 1; zoom.value = 1; centrar(); });
        marco.addEventListener("wheel", function (e) { e.preventDefault(); acercar(st.z * (e.deltaY < 0 ? 1.08 : 1 / 1.08)); }, { passive: false });
        var arrastre = null;
        marco.addEventListener("pointerdown", function (e) { arrastre = { px: e.clientX, py: e.clientY, x: st.x, y: st.y }; marco.setPointerCapture(e.pointerId); marco.classList.add("moviendo"); });
        marco.addEventListener("pointermove", function (e) {
            if (!arrastre) return;
            st.x = arrastre.x + (e.clientX - arrastre.px); st.y = arrastre.y + (e.clientY - arrastre.py);
            limitar(); dibujar();
        });
        var soltar = function () { arrastre = null; marco.classList.remove("moviendo"); };
        marco.addEventListener("pointerup", soltar); marco.addEventListener("pointercancel", soltar);
        marco.addEventListener("keydown", function (e) {
            var paso = e.shiftKey ? 40 : 10, usado = true;
            if (e.key === "ArrowLeft") st.x += paso; else if (e.key === "ArrowRight") st.x -= paso;
            else if (e.key === "ArrowUp") st.y += paso; else if (e.key === "ArrowDown") st.y -= paso;
            else if (e.key === "+" || e.key === "=") { acercar(st.z + 0.25); } else if (e.key === "-") { acercar(st.z - 0.25); }
            else usado = false;
            if (usado) { e.preventDefault(); limitar(); dibujar(); }
        });
        div.querySelector("[data-recorte-usar]").addEventListener("click", function () {
            var boton = this, d = dims(), s = escala();
            var cw = st.W / s, ch = st.H / s, k = Math.min(1, LADO_MAXIMO / Math.max(cw, ch));
            var salida = document.createElement("canvas");
            salida.width = Math.max(1, Math.round(cw * k)); salida.height = Math.max(1, Math.round(ch * k));
            pintar(salida.getContext("2d"), salida.width, salida.height);
            boton.disabled = true;
            salida.toBlob(function (blob) {
                boton.disabled = false;
                if (!blob) return;
                st.aceptado = true;
                var listo = st.listo;
                bootstrap.Modal.getOrCreateInstance(div).hide();
                listo(new File([blob], "foto.jpg", { type: "image/jpeg" }));
            }, "image/jpeg", 0.88);
        });
        div.addEventListener("shown.bs.modal", function () {
            st.W = marco.clientWidth; st.H = marco.clientHeight;
            centrar(); marco.focus();
        });
        div.addEventListener("hidden.bs.modal", function () { if (!st.aceptado && st.cancelado) st.cancelado(); });
        recorte = { div: div, st: st, dibujar: dibujar };
        return recorte;
    }
    function abrirRecorte(origen, listo, cancelado) {
        if (!window.bootstrap) { if (origen instanceof File) listo(origen); return; }
        var r = armarRecorte(), img = new Image();
        img.onload = function () {
            r.st.img = img; r.st.giro = 0; r.st.z = 1; r.st.listo = listo; r.st.cancelado = cancelado; r.st.aceptado = false;
            r.div.querySelector("[data-recorte-zoom]").value = 1;
            bootstrap.Modal.getOrCreateInstance(r.div).show();
        };
        img.onerror = function () { avisoFlotante("No se pudo abrir esa foto. Pruebe con otra.", true); if (cancelado) cancelado(); };
        img.src = origen instanceof File ? URL.createObjectURL(origen) : origen;
    }
    var esFoto = function (f) { return f && /^image\/(jpeg|png|webp)$/.test(f.type); };
    var conArchivos = function (e) { return e.dataTransfer && Array.prototype.indexOf.call(e.dataTransfer.types, "Files") >= 0; };

    // Aviso que aparece abajo unos segundos (para lo que se hace sin cambiar de página).
    function avisoFlotante(texto, error) {
        var caja = document.querySelector(".aviso-flotante");
        if (!caja) {
            caja = document.createElement("div");
            caja.className = "aviso-flotante";
            caja.setAttribute("role", "status");
            document.body.appendChild(caja);
        }
        caja.textContent = texto;
        caja.classList.toggle("error", !!error);
        caja.classList.add("visible");
        clearTimeout(caja.espera);
        caja.espera = setTimeout(function () { caja.classList.remove("visible"); }, error ? 6000 : 3500);
    }

    // Lista de vestidos: soltar una foto sobre la tarjeta abre el recortador y la guarda en ese vestido,
    // sin abrir el formulario. Se escucha en el documento porque la búsqueda en vivo vuelve a dibujar las tarjetas.
    var token = document.querySelector('input[name="__RequestVerificationToken"]');
    if (token && document.querySelector("[data-subir-foto]")) {
        var tarjetaDe = function (e) { return e.target.closest && e.target.closest("[data-subir-foto]"); };
        var marcada = null;
        var marcarTarjeta = function (t) {
            if (marcada === t) return;
            if (marcada) marcada.classList.remove("soltando");
            marcada = t;
            if (t) t.classList.add("soltando");
        };
        document.addEventListener("dragover", function (e) {
            if (!conArchivos(e)) return;
            e.preventDefault();
            var t = tarjetaDe(e);
            e.dataTransfer.dropEffect = t ? "copy" : "none";
            marcarTarjeta(t);
        });
        document.addEventListener("dragleave", function (e) { if (!e.relatedTarget) marcarTarjeta(null); });
        document.addEventListener("drop", function (e) {
            if (!conArchivos(e)) return;
            e.preventDefault();
            var t = tarjetaDe(e);
            marcarTarjeta(null);
            if (!t) return;
            var f = e.dataTransfer.files[0];
            if (!esFoto(f)) { avisoFlotante("Ese archivo no es una foto. Use una foto JPG, PNG o WEBP.", true); return; }
            abrirRecorte(f, function (lista) {
                t.classList.add("subiendo");
                var datos = new FormData();
                datos.append("foto", lista);
                fetch(t.getAttribute("data-subir-foto"), { method: "POST", body: datos, headers: { "RequestVerificationToken": token.value } })
                    .then(function (r) { return r.json().catch(function () { return { ok: false, mensaje: "No se pudo guardar la foto. Pruebe de nuevo." }; }); })
                    .then(function (d) {
                        t.classList.remove("subiendo");
                        if (!d.ok) { avisoFlotante(d.mensaje, true); return; }
                        var muestra = t.querySelector(".muestra");
                        var foto = muestra.querySelector("img.foto");
                        if (!foto) {
                            foto = document.createElement("img");
                            foto.className = "foto"; foto.alt = "";
                            muestra.insertBefore(foto, muestra.firstChild);
                            var dibujo = muestra.querySelector(":scope > .ico");
                            if (dibujo) dibujo.remove();
                            muestra.classList.add("con-foto");
                        }
                        foto.src = d.url;
                        avisoFlotante(d.mensaje);
                    })
                    .catch(function () { t.classList.remove("subiendo"); avisoFlotante("No se pudo guardar la foto: revise la conexión.", true); });
            });
        });
    }

    // Recuadros de foto de los formularios (vestido y fotos del inicio de sesión): elegir o soltar una foto
    // abre el recortador; «Ajustar» vuelve a recortar la foto elegida o la que ya estaba guardada.
    document.querySelectorAll("[data-foto]").forEach(function (cajaFoto) {
        var archivoFoto = cajaFoto.querySelector("[data-foto-archivo]");
        var vista = cajaFoto.querySelector("[data-foto-vista]");
        var sinFoto = cajaFoto.querySelector("[data-foto-sin]");
        var ayudaFoto = cajaFoto.querySelector("[data-foto-ayuda]");
        var textoBoton = cajaFoto.querySelector("[data-foto-texto]");
        var quitar = cajaFoto.querySelector("[data-foto-quitar]");
        var ajustar = cajaFoto.querySelector("[data-foto-ajustar]");
        var guardar = cajaFoto.querySelector("[data-foto-guardar]");
        var guardada = vista.getAttribute("src");   // la foto que ya estaba guardada (o null)
        var elegida = null;                          // la foto original que eligió la persona (para volver a recortarla)
        var ayudaInicial = ayudaFoto.textContent;
        var mostrar = function (url) {
            vista.hidden = !url; sinFoto.hidden = !!url;
            if (url) vista.src = url; else vista.removeAttribute("src");
            if (ajustar) ajustar.hidden = !url;
        };
        var usar = function (recortada) {
            var dt = new DataTransfer();
            dt.items.add(recortada);
            archivoFoto.files = dt.files;
            mostrar(URL.createObjectURL(recortada));
            if (quitar) quitar.checked = false;
            if (guardar) guardar.hidden = false;
            textoBoton.textContent = "Cambiar foto";
            ayudaFoto.classList.remove("text-danger");
            ayudaFoto.textContent = "Foto lista (" + Math.max(1, Math.round(recortada.size / 1024)) + " KB): se guarda al tocar «" + (guardar ? guardar.textContent.trim() : "Guardar") + "».";
        };
        var recortar = function (origen) {
            abrirRecorte(origen, usar, function () { if (!archivoFoto.files.length) archivoFoto.value = ""; });
        };
        if (ajustar) {
            ajustar.hidden = !guardada;
            ajustar.addEventListener("click", function () { recortar(elegida || guardada); });
        }
        if (quitar) quitar.addEventListener("change", function () {
            if (quitar.checked) { archivoFoto.value = ""; elegida = null; mostrar(null); ayudaFoto.textContent = ayudaInicial; }
            else mostrar(guardada);
        });
        var recibir = function (f) {
            if (!f) return;
            if (!esFoto(f)) {
                ayudaFoto.textContent = "Ese archivo no es una foto. Elija una foto JPG, PNG o WEBP.";
                ayudaFoto.classList.add("text-danger"); return;
            }
            elegida = f;
            recortar(f);
        };
        archivoFoto.addEventListener("change", function () {
            var f = archivoFoto.files && archivoFoto.files[0];
            archivoFoto.value = "";              // se vuelve a llenar con la foto recortada al tocar «Usar esta foto»
            recibir(f);
        });

        // Arrastrar y soltar sobre el recuadro.
        var contador = 0;
        var marcar = function (si) { cajaFoto.classList.toggle("soltando", si); };
        cajaFoto.addEventListener("dragenter", function (e) { if (!conArchivos(e)) return; e.preventDefault(); contador++; marcar(true); });
        cajaFoto.addEventListener("dragover", function (e) { if (!conArchivos(e)) return; e.preventDefault(); e.dataTransfer.dropEffect = "copy"; });
        cajaFoto.addEventListener("dragleave", function () { contador = Math.max(0, contador - 1); if (!contador) marcar(false); });
        cajaFoto.addEventListener("drop", function (e) {
            e.preventDefault(); contador = 0; marcar(false);
            recibir(e.dataTransfer && e.dataTransfer.files[0]);
        });
    });

    // Si la foto se suelta fuera del recuadro, que el navegador no la abra y se pierda lo escrito en el formulario.
    if (document.querySelector("[data-foto]")) {
        ["dragover", "drop"].forEach(function (tipo) {
            window.addEventListener(tipo, function (e) { if (!e.target.closest || !e.target.closest("[data-foto]")) e.preventDefault(); });
        });
    }

    // Evitar el doble clic: al enviar un formulario que guarda algo, el botón se desactiva y dice «Un momento…».
    // (Si un confirm() o la validación cancelan el envío, el evento llega ya cancelado y no se toca nada.)
    document.addEventListener("submit", function (e) {
        var form = e.target;
        if (e.defaultPrevented || (form.method || "").toLowerCase() !== "post") return;
        var boton = e.submitter || form.querySelector("button[type=submit], button:not([type])");
        if (!boton || boton.disabled) return;
        if (boton.name) {   // el valor del botón no viaja si está desactivado: se copia a un campo oculto
            var oculto = document.createElement("input");
            oculto.type = "hidden"; oculto.name = boton.name; oculto.value = boton.value;
            form.appendChild(oculto);
        }
        boton.dataset.textoOriginal = boton.innerHTML;
        setTimeout(function () {
            boton.disabled = true;
            boton.setAttribute("aria-busy", "true");
            boton.innerHTML = '<span class="spinner-border spinner-border-sm" aria-hidden="true"></span> Un momento…';
        }, 0);
    });
    // Al volver con «Atrás», los botones vuelven a la normalidad.
    window.addEventListener("pageshow", function () {
        document.querySelectorAll("button[aria-busy=true]").forEach(function (b) {
            b.disabled = false; b.removeAttribute("aria-busy");
            if (b.dataset.textoOriginal) b.innerHTML = b.dataset.textoOriginal;
        });
    });

    // Búsqueda en vivo (Clientes y Vestidos): al escribir o elegir un filtro se actualiza la lista sola.
    // Sin JavaScript, el botón Buscar sigue funcionando como siempre.
    document.querySelectorAll("form[data-en-vivo]").forEach(function (form) {
        var resultados = document.querySelector("[data-resultados]");
        var conteo = document.querySelector("[data-conteo]");
        if (!resultados) return;
        form.querySelectorAll("[data-sin-js]").forEach(function (b) { b.hidden = true; });
        var espera, pedido = 0;

        function buscar() {
            var url = form.getAttribute("action") || location.pathname;
            var query = new URLSearchParams(new FormData(form));
            Array.from(query.keys()).forEach(function (k) { if (!query.get(k)) query.delete(k); });
            var destino = url + (query.toString() ? "?" + query : "");
            var este = ++pedido;
            resultados.classList.add("buscando");
            fetch(destino, { headers: { "X-Requested-With": "fetch" } })
                .then(function (r) { return r.text(); })
                .then(function (html) {
                    if (este !== pedido) return; // llegó una respuesta vieja: se ignora
                    var doc = new DOMParser().parseFromString(html, "text/html");
                    var nuevos = doc.querySelector("[data-resultados]");
                    var nuevoConteo = doc.querySelector("[data-conteo]");
                    if (nuevos) resultados.innerHTML = nuevos.innerHTML;
                    if (nuevoConteo && conteo) conteo.innerHTML = nuevoConteo.innerHTML;
                    history.replaceState(null, "", destino);
                    var quitar = form.querySelector("[data-quitar]");
                    if (quitar) quitar.hidden = !query.toString();
                })
                .finally(function () { if (este === pedido) resultados.classList.remove("buscando"); });
        }

        form.addEventListener("input", function (e) {
            if (e.target.tagName !== "INPUT") return;
            clearTimeout(espera);
            espera = setTimeout(buscar, 250);
        });
        form.addEventListener("change", function (e) {
            if (e.target.tagName === "SELECT" || e.target.type === "date") { clearTimeout(espera); buscar(); }
        });
        form.addEventListener("submit", function (e) { e.preventDefault(); clearTimeout(espera); buscar(); });
    });

    // Si la persona no eligió un tema, sigue el del sistema cuando cambia.
    var consulta = window.matchMedia ? matchMedia("(prefers-color-scheme: dark)") : null;
    if (consulta && consulta.addEventListener) {
        consulta.addEventListener("change", function (m) {
            var guardado = null;
            try { guardado = localStorage.getItem("tema"); } catch (_) { }
            if (!guardado) aplicar(m.matches ? "oscuro" : "claro");
        });
    }

    // Imprimir un PDF (el comprobante del alquiler) sin salir de la página: se carga en un marco escondido
    // y se abre la ventana de impresión. Si el navegador no lo deja (algunos celulares), se abre el PDF en otra pestaña.
    document.addEventListener("click", function (e) {
        var enlace = e.target.closest("[data-imprimir-pdf]");
        if (!enlace || e.ctrlKey || e.metaKey || e.shiftKey) return;
        e.preventDefault();
        if (/Android|iPhone|iPad/i.test(navigator.userAgent)) { window.open(enlace.href, "_blank"); return; }
        var anterior = document.getElementById("marcoImprimir");
        if (anterior) anterior.remove();
        var marco = document.createElement("iframe");
        marco.id = "marcoImprimir";
        marco.title = "Comprobante para imprimir";
        marco.setAttribute("aria-hidden", "true");
        marco.tabIndex = -1;
        marco.style.cssText = "position:fixed;right:0;bottom:0;width:1px;height:1px;border:0;opacity:0;pointer-events:none;";
        marco.onload = function () {
            // El visor de PDF del navegador tarda un poco en estar listo después de cargar.
            setTimeout(function () {
                try { marco.contentWindow.focus(); marco.contentWindow.print(); }
                catch (_) { window.open(enlace.href, "_blank"); }
            }, 500);
        };
        marco.src = enlace.href;
        document.body.appendChild(marco);
    });
})();
