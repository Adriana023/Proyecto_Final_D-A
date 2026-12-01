(function () {
    const STORAGE_KEY = "cycr_accesibilidad_wcag_v1";
    const NIVELES_TEXTO = [100, 115, 130, 150, 175, 200];

    const estadoDefecto = {
        escalaTexto: 100,
        contraste: "normal",
        daltonismo: "ninguno",
        miopia: false,
        narradorAuto: false,
        velocidadVoz: 1.0
    };

    let estado = cargarEstado();
    let ultimoElementoLeido = null;

    function cargarEstado() {
        try {
            const guardado = localStorage.getItem(STORAGE_KEY);
            if (!guardado) return { ...estadoDefecto };
            const parsed = JSON.parse(guardado);
            const merged = { ...estadoDefecto, ...parsed };
            if (!NIVELES_TEXTO.includes(Number(merged.escalaTexto))) {
                merged.escalaTexto = 100;
            }
            return merged;
        } catch {
            return { ...estadoDefecto };
        }
    }

    function guardarEstado() {
        try {
            localStorage.setItem(STORAGE_KEY, JSON.stringify(estado));
        } catch {
            // Ignorar si localStorage no está disponible
        }
    }

    function aplicarPreferencias() {
        const html = document.documentElement;
        html.style.fontSize = estado.escalaTexto + "%";

        html.classList.remove("acc-contraste-alto", "acc-contraste-oscuro");
        if (estado.contraste === "alto") html.classList.add("acc-contraste-alto");
        if (estado.contraste === "oscuro") html.classList.add("acc-contraste-oscuro");

        html.classList.remove(
            "acc-daltonismo-protanopia",
            "acc-daltonismo-deuteranopia",
            "acc-daltonismo-tritanopia",
            "acc-daltonismo-acromatopsia"
        );
        if (estado.daltonismo && estado.daltonismo !== "ninguno") {
            html.classList.add("acc-daltonismo-" + estado.daltonismo);
        }

        html.classList.toggle("acc-miopia", Boolean(estado.miopia));
        html.classList.toggle(
            "acc-foco-reforzado",
            Boolean(estado.miopia || estado.contraste !== "normal" || estado.narradorAuto)
        );

        actualizarUI();
    }

    function actualizarUI() {
        const indicadorTexto = document.getElementById("accValorTexto");
        if (indicadorTexto) indicadorTexto.textContent = estado.escalaTexto + "%";

        const btnMenos = document.getElementById("accTextoMenos");
        const btnMas = document.getElementById("accTextoMas");
        const idx = NIVELES_TEXTO.indexOf(estado.escalaTexto);
        if (btnMenos) btnMenos.disabled = idx <= 0;
        if (btnMas) btnMas.disabled = idx >= NIVELES_TEXTO.length - 1;

        document.querySelectorAll("[data-acc-contraste]").forEach(btn => {
            const activo = btn.getAttribute("data-acc-contraste") === estado.contraste;
            btn.setAttribute("aria-pressed", String(activo));
            btn.classList.toggle("activo", activo);
        });

        document.querySelectorAll("[data-acc-daltonismo]").forEach(btn => {
            const activo = btn.getAttribute("data-acc-daltonismo") === estado.daltonismo;
            btn.setAttribute("aria-pressed", String(activo));
            btn.classList.toggle("activo", activo);
        });

        const btnMiopia = document.getElementById("accBtnMiopia");
        if (btnMiopia) {
            btnMiopia.setAttribute("aria-pressed", String(estado.miopia));
            btnMiopia.classList.toggle("activo", estado.miopia);
        }

        const btnNarradorAuto = document.getElementById("accBtnNarradorAuto");
        if (btnNarradorAuto) {
            btnNarradorAuto.setAttribute("aria-pressed", String(estado.narradorAuto));
            btnNarradorAuto.classList.toggle("activo", estado.narradorAuto);
        }

        const lblEstado = document.getElementById("accEstadoLive");
        if (lblEstado) {
            lblEstado.textContent =
                `Texto ${estado.escalaTexto}%, contraste ${estado.contraste}, daltonismo ${estado.daltonismo}, miopía ${estado.miopia ? "activa" : "inactiva"}.`;
        }
    }

    function obtenerVozEspanol() {
        if (!("speechSynthesis" in window)) return null;
        const voces = window.speechSynthesis.getVoices() || [];
        return (
            voces.find(v => /es-PE|es-419|es-MX|es-ES|es-US/i.test(v.lang)) ||
            voces.find(v => v.lang && v.lang.toLowerCase().startsWith("es")) ||
            null
        );
    }

    function limpiarResaltadoLectura() {
        if (ultimoElementoLeido) {
            ultimoElementoLeido.classList.remove("cycr-leyendo-ahora");
            ultimoElementoLeido = null;
        }
    }

    function hablar(texto, elementoVisual) {
        if (!("speechSynthesis" in window)) return;
        const limpio = (texto || "").replace(/\s+/g, " ").trim();
        if (!limpio) return;

        window.speechSynthesis.cancel();
        limpiarResaltadoLectura();

        if (elementoVisual && !elementoVisual.closest(".cycr-acc-topbar")) {
            elementoVisual.classList.add("cycr-leyendo-ahora");
            ultimoElementoLeido = elementoVisual;
        }

        const fragmento = limpio.length > 2500 ? limpio.slice(0, 2500) + "..." : limpio;
        const utter = new SpeechSynthesisUtterance(fragmento);
        const voz = obtenerVozEspanol();
        if (voz) utter.voice = voz;
        utter.lang = voz?.lang || "es-PE";
        utter.rate = estado.velocidadVoz;
        utter.pitch = 1.0;

        utter.onend = limpiarResaltadoLectura;
        utter.onerror = limpiarResaltadoLectura;

        window.speechSynthesis.speak(utter);
    }

    function extraerTextoAccesible(el) {
        if (!el) return "";
        if (el.getAttribute("aria-label")) return el.getAttribute("aria-label");

        if (el.matches("input, select, textarea")) {
            const id = el.id;
            const label = id ? document.querySelector(`label[for="${CSS.escape(id)}"]`) : null;
            const nombreCampo = label
                ? label.innerText
                : (el.placeholder || el.name || "Campo");

            if (el.type === "checkbox" || el.type === "radio") {
                return `${nombreCampo}. ${el.checked ? "Marcado" : "Sin marcar"}`;
            }
            if (el.tagName === "SELECT") {
                const opcion = el.options[el.selectedIndex]?.text || "Sin selección";
                return `${nombreCampo}. Seleccionado: ${opcion}`;
            }
            if (el.type === "password") {
                return `${nombreCampo}. Campo de contraseña`;
            }
            return `${nombreCampo}. ${el.value ? "Contenido: " + el.value : "Vacío"}`;
        }

        if (el.matches("a, button")) {
            return el.innerText || el.title || "";
        }

        return "";
    }

    function leerContenidoPrincipal() {
        const main = document.querySelector("main") || document.body;
        const clon = main.cloneNode(true);
        clon.querySelectorAll("script, style, svg, noscript").forEach(n => n.remove());
        const texto = clon.innerText || clon.textContent || "";
        hablar(texto || "No hay contenido legible en esta pantalla.", main);
    }

    function leerTextoSeleccionado() {
        const seleccion = window.getSelection ? window.getSelection().toString().trim() : "";
        if (seleccion) {
            hablar(seleccion);
        } else {
            hablar("Selecciona un texto y pulsa Leer selección, o usa Leer pantalla.");
        }
    }

    document.addEventListener("focusin", function (e) {
        if (!estado.narradorAuto) return;
        const target = e.target;
        if (!target || target.closest(".cycr-acc-topbar")) return;
        const texto = extraerTextoAccesible(target);
        if (texto) hablar(texto, target);
    });

    function init() {
        aplicarPreferencias();

        if ("speechSynthesis" in window) {
            window.speechSynthesis.getVoices();
            if (typeof window.speechSynthesis.addEventListener === "function") {
                window.speechSynthesis.addEventListener("voiceschanged", () => {
                    window.speechSynthesis.getVoices();
                });
            }
        }

        const btnAbrir = document.getElementById("cycrAccTrigger");
        const menu = document.getElementById("cycrAccDropdown");
        const btnCerrar = document.getElementById("cycrAccClose");
        const contenedor = document.querySelector(".cycr-acc-topbar");

        function toggleMenu(forzar) {
            if (!menu || !btnAbrir) return;
            const abrir = typeof forzar === "boolean" ? forzar : !menu.classList.contains("abierto");
            menu.classList.toggle("abierto", abrir);
            btnAbrir.setAttribute("aria-expanded", String(abrir));
        }

        btnAbrir?.addEventListener("click", function (e) {
            e.stopPropagation();
            toggleMenu();
        });

        btnCerrar?.addEventListener("click", function (e) {
            e.stopPropagation();
            toggleMenu(false);
            btnAbrir?.focus();
        });

        document.addEventListener("click", function (e) {
            if (menu?.classList.contains("abierto") && contenedor && !contenedor.contains(e.target)) {
                toggleMenu(false);
            }
        });

        document.addEventListener("keydown", function (e) {
            if (e.altKey && e.key && e.key.toLowerCase() === "a") {
                e.preventDefault();
                toggleMenu();
            } else if (e.key === "Escape" && menu?.classList.contains("abierto")) {
                toggleMenu(false);
                btnAbrir?.focus();
            }
        });

        document.getElementById("accTextoMas")?.addEventListener("click", () => {
            const idx = NIVELES_TEXTO.indexOf(estado.escalaTexto);
            if (idx < NIVELES_TEXTO.length - 1) {
                estado.escalaTexto = NIVELES_TEXTO[idx + 1];
                guardarEstado();
                aplicarPreferencias();
            }
        });

        document.getElementById("accTextoMenos")?.addEventListener("click", () => {
            const idx = NIVELES_TEXTO.indexOf(estado.escalaTexto);
            if (idx > 0) {
                estado.escalaTexto = NIVELES_TEXTO[idx - 1];
                guardarEstado();
                aplicarPreferencias();
            }
        });

        document.querySelectorAll("[data-acc-contraste]").forEach(btn => {
            btn.addEventListener("click", () => {
                const valor = btn.getAttribute("data-acc-contraste");
                if (valor) {
                    estado.contraste = valor;
                    guardarEstado();
                    aplicarPreferencias();
                }
            });
        });

        document.querySelectorAll("[data-acc-daltonismo]").forEach(btn => {
            btn.addEventListener("click", () => {
                const valor = btn.getAttribute("data-acc-daltonismo");
                if (valor) {
                    estado.daltonismo = valor;
                    guardarEstado();
                    aplicarPreferencias();
                }
            });
        });

        document.getElementById("accBtnMiopia")?.addEventListener("click", () => {
            estado.miopia = !estado.miopia;
            if (estado.miopia && estado.escalaTexto < 115) {
                estado.escalaTexto = 115;
            }
            guardarEstado();
            aplicarPreferencias();
        });

        document.getElementById("accLeerPantalla")?.addEventListener("click", leerContenidoPrincipal);
        document.getElementById("accLeerSeleccion")?.addEventListener("click", leerTextoSeleccionado);

        document.getElementById("accPausarVoz")?.addEventListener("click", () => {
            if (!("speechSynthesis" in window)) return;
            if (window.speechSynthesis.paused) {
                window.speechSynthesis.resume();
            } else if (window.speechSynthesis.speaking) {
                window.speechSynthesis.pause();
            }
        });

        document.getElementById("accDetenerVoz")?.addEventListener("click", () => {
            if ("speechSynthesis" in window) window.speechSynthesis.cancel();
            limpiarResaltadoLectura();
        });

        document.getElementById("accBtnNarradorAuto")?.addEventListener("click", () => {
            estado.narradorAuto = !estado.narradorAuto;
            guardarEstado();
            aplicarPreferencias();
            if (estado.narradorAuto) {
                hablar("Lectura automática al enfocar campos activada.");
            }
        });

        document.getElementById("accRestablecer")?.addEventListener("click", () => {
            if ("speechSynthesis" in window) window.speechSynthesis.cancel();
            limpiarResaltadoLectura();
            estado = { ...estadoDefecto };
            guardarEstado();
            aplicarPreferencias();
        });
    }

    aplicarPreferencias();

    if (document.readyState === "loading") {
        document.addEventListener("DOMContentLoaded", init);
    } else {
        init();
    }
})();