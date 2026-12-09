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

    // Foto del vestido: vista previa al elegirla y, antes de subirla, se achica a 1400 px como máximo
    // (una foto del celular pasa de 4-8 MB a unos 300 KB). Si algo falla, se sube la original.
    document.querySelectorAll("[data-foto]").forEach(function (cajaFoto) {
        var archivoFoto = cajaFoto.querySelector("[data-foto-archivo]");
        var vista = cajaFoto.querySelector("[data-foto-vista]");
        var sinFoto = cajaFoto.querySelector("[data-foto-sin]");
        var ayudaFoto = cajaFoto.querySelector("[data-foto-ayuda]");
        var textoBoton = cajaFoto.querySelector("[data-foto-texto]");
        var quitar = cajaFoto.querySelector("[data-foto-quitar]");
        var original = vista.getAttribute("src");
        var mostrar = function (url) {
            vista.hidden = !url; sinFoto.hidden = !!url;
            if (url) vista.src = url; else vista.removeAttribute("src");
        };
        if (quitar) quitar.addEventListener("change", function () {
            if (quitar.checked) { archivoFoto.value = ""; mostrar(null); }
            else mostrar(original);
        });
        archivoFoto.addEventListener("change", function () {
            var f = archivoFoto.files && archivoFoto.files[0];
            if (!f) return;
            if (!/^image\/(jpeg|png|webp)$/.test(f.type)) {
                ayudaFoto.textContent = "Ese archivo no es una foto. Elija una foto JPG, PNG o WEBP.";
                ayudaFoto.classList.add("text-danger"); archivoFoto.value = ""; return;
            }
            ayudaFoto.classList.remove("text-danger");
            if (quitar) quitar.checked = false;
            var url = URL.createObjectURL(f);
            mostrar(url);
            var guardar = cajaFoto.querySelector("[data-foto-guardar]");
            if (guardar) guardar.hidden = false;
            textoBoton.textContent = "Cambiar foto";
            var img = new Image();
            img.onload = function () {
                var max = 1400, escala = Math.min(1, max / Math.max(img.naturalWidth, img.naturalHeight));
                if (escala === 1 && f.size < 1.5 * 1024 * 1024) { ayudaFoto.textContent = "Foto lista: se guarda al tocar «Guardar»."; return; }
                var lienzo = document.createElement("canvas");
                lienzo.width = Math.round(img.naturalWidth * escala); lienzo.height = Math.round(img.naturalHeight * escala);
                lienzo.getContext("2d").drawImage(img, 0, 0, lienzo.width, lienzo.height);
                lienzo.toBlob(function (blob) {
                    if (!blob || typeof DataTransfer === "undefined") return;
                    var dt = new DataTransfer();
                    dt.items.add(new File([blob], "foto.jpg", { type: "image/jpeg" }));
                    archivoFoto.files = dt.files;
                    ayudaFoto.textContent = "Foto lista (" + Math.max(1, Math.round(blob.size / 1024)) + " KB): se guarda al tocar «Guardar».";
                }, "image/jpeg", 0.85);
            };
            img.src = url;
        });
    });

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
})();
