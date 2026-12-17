// Paginación de tablas largas: muestra 20 filas por página y un paginador debajo.
//
// Se activa marcando la tabla con data-paginar (o data-paginar="50" para otro tamaño).
// Trabaja sobre las filas que ya trae la página, así que no cambia lo que se consulta en la
// base ni los totales, indicadores o exportaciones, que siguen calculándose con todo el listado.
//
// Convive con los buscadores que ocultan filas (style.display, d-none, hidden): pagina solo lo
// que el buscador deja visible y vuelve a la página 1 cuando cambia el resultado. Las filas
// desplegables de Bootstrap (tr.collapse) o marcadas con data-paginar-detalle viajan con la
// fila anterior. La página elegida se recuerda solo al volver con Atrás o al recargar.
(function () {
    'use strict';

    var CLASE_OCULTA = 'tabla-pag-oculta';
    var PREDETERMINADO = 20;

    function ocultaPorOtro(fila) {
        return fila.hidden || fila.style.display === 'none' || fila.classList.contains('d-none');
    }

    // Bootstrap cambia .collapse por .collapsing mientras anima: se marca la fila la primera vez
    // para que abrir o cerrar un detalle no la convierta en otra fila ni regrese a la página 1.
    function esDetalle(fila) {
        if (fila.hasAttribute('data-paginar-detalle')) return true;
        if (fila.classList.contains('collapse') || fila.classList.contains('collapsing')) {
            fila.setAttribute('data-paginar-detalle', '');
            return true;
        }
        return false;
    }

    // Agrupa cada fila principal con sus filas de detalle.
    function grupos(tabla) {
        var lista = [];
        Array.prototype.forEach.call(tabla.tBodies, function (cuerpo) {
            Array.prototype.forEach.call(cuerpo.rows, function (fila) {
                if (esDetalle(fila) && lista.length) {
                    lista[lista.length - 1].push(fila);
                } else {
                    lista.push([fila]);
                }
            });
        });
        return lista;
    }

    function volviendo() {
        var navegacion = performance.getEntriesByType && performance.getEntriesByType('navigation')[0];
        return !!navegacion && (navegacion.type === 'back_forward' || navegacion.type === 'reload');
    }

    // En pantallas angostas se muestran menos números para que el paginador quepa en una línea.
    var angosta = window.matchMedia('(max-width: 575.98px)');

    function numerosVisibles(actual, total) {
        if (angosta.matches && total > 5) {
            var cortas = [1];
            if (actual > 2) cortas.push('…');
            if (actual !== 1 && actual !== total) cortas.push(actual);
            if (actual < total - 1) cortas.push('…');
            cortas.push(total);
            return cortas;
        }
        if (total <= 7) {
            return Array.from({ length: total }, function (_, i) { return i + 1; });
        }
        var paginas = [1];
        var desde = Math.max(2, actual - 1);
        var hasta = Math.min(total - 1, actual + 1);
        if (actual <= 3) { desde = 2; hasta = 4; }
        if (actual >= total - 2) { desde = total - 3; hasta = total - 1; }
        if (desde > 2) paginas.push('…');
        for (var p = desde; p <= hasta; p++) paginas.push(p);
        if (hasta < total - 1) paginas.push('…');
        paginas.push(total);
        return paginas;
    }

    function Paginador(tabla, indice) {
        this.tabla = tabla;
        this.tamano = parseInt(tabla.getAttribute('data-paginar'), 10) || PREDETERMINADO;
        this.pagina = 1;
        this.firma = null;
        this.clave = 'paginacion:' + location.pathname + location.search + ':' + indice;

        var ancla = tabla.closest('.table-responsive') || tabla;
        this.contenedor = document.createElement('nav');
        this.contenedor.className = 'tabla-paginador';
        this.contenedor.setAttribute('aria-label', 'Páginas de la tabla');
        ancla.parentNode.insertBefore(this.contenedor, ancla.nextSibling);

        // Solo al volver con Atrás o al recargar: entrar desde el menú siempre muestra los más recientes.
        var guardada = volviendo() ? parseInt(sessionStorage.getItem(this.clave), 10) : NaN;
        this.paginaGuardada = guardada > 1 ? guardada : null;

        this.contenedor.addEventListener('click', this.alPulsar.bind(this));
        this.observar();
        this.actualizar();
    }

    Paginador.prototype.observar = function () {
        var self = this;
        var pendiente = false;
        var observador = new MutationObserver(function (cambios) {
            // Solo importan las filas: altas, bajas o cambios de visibilidad hechos por otros.
            var relevante = cambios.some(function (c) {
                return c.type === 'childList' || (c.target.tagName === 'TR' && !self.aplicando);
            });
            if (!relevante || pendiente) return;
            pendiente = true;
            requestAnimationFrame(function () { pendiente = false; self.actualizar(); });
        });
        Array.prototype.forEach.call(this.tabla.tBodies, function (cuerpo) {
            observador.observe(cuerpo, { childList: true, subtree: true, attributes: true, attributeFilter: ['style', 'class', 'hidden'] });
        });
    };

    Paginador.prototype.candidatos = function () {
        return grupos(this.tabla).filter(function (g) { return !ocultaPorOtro(g[0]); });
    };

    Paginador.prototype.actualizar = function () {
        var lista = this.candidatos();
        var firma = lista.length + ':' + lista.map(function (g) { return g[0].rowIndex; }).join(',');
        if (this.firma !== null && firma !== this.firma) {
            // El buscador cambió el resultado: se empieza desde el principio.
            this.pagina = 1;
        }
        this.firma = firma;

        var totalPaginas = Math.max(1, Math.ceil(lista.length / this.tamano));
        if (this.paginaGuardada) {
            this.pagina = Math.min(this.paginaGuardada, totalPaginas);
            this.paginaGuardada = null;
        }
        this.pagina = Math.min(Math.max(1, this.pagina), totalPaginas);
        this.mostrar(lista, totalPaginas);
    };

    Paginador.prototype.mostrar = function (lista, totalPaginas) {
        var inicio = (this.pagina - 1) * this.tamano;
        var fin = inicio + this.tamano;
        var visibles = new Set();
        lista.slice(inicio, fin).forEach(function (g) { g.forEach(function (f) { visibles.add(f); }); });

        this.aplicando = true;
        grupos(this.tabla).forEach(function (g) {
            g.forEach(function (fila) { fila.classList.toggle(CLASE_OCULTA, !visibles.has(fila) && !ocultaPorOtro(g[0])); });
        });
        // Las filas ocultas por el buscador no llevan la marca: así el buscador sigue mandando.
        this.aplicando = false;

        if (lista.length <= this.tamano) {
            this.contenedor.hidden = true;
            this.contenedor.innerHTML = '';
            sessionStorage.removeItem(this.clave);
            return;
        }

        this.contenedor.hidden = false;
        var desde = inicio + 1;
        var hasta = Math.min(fin, lista.length);
        var html = '<span class="tabla-paginador__resumen">Mostrando ' + desde + '–' + hasta +
            ' de ' + lista.length + ' registros</span><ul class="pagination mb-0">';
        html += this.boton('<span aria-hidden="true">‹</span><span class="tabla-paginador__texto"> Anterior</span>', this.pagina - 1, this.pagina === 1, false, 'Página anterior');
        var self = this;
        numerosVisibles(this.pagina, totalPaginas).forEach(function (p) {
            html += p === '…'
                ? '<li class="page-item disabled"><span class="page-link">…</span></li>'
                : self.boton(String(p), p, false, p === self.pagina, 'Página ' + p);
        });
        html += this.boton('<span class="tabla-paginador__texto">Siguiente </span><span aria-hidden="true">›</span>', this.pagina + 1, this.pagina === totalPaginas, false, 'Página siguiente');
        this.contenedor.innerHTML = html + '</ul>';
        sessionStorage.setItem(this.clave, String(this.pagina));
    };

    Paginador.prototype.boton = function (texto, pagina, deshabilitado, activo, etiqueta) {
        var clase = 'page-item' + (deshabilitado ? ' disabled' : '') + (activo ? ' active' : '');
        var actual = activo ? ' aria-current="page"' : '';
        return '<li class="' + clase + '"><button type="button" class="page-link" data-pagina="' + pagina +
            '" aria-label="' + etiqueta + '"' + actual + (deshabilitado ? ' disabled' : '') + '>' + texto + '</button></li>';
    };

    Paginador.prototype.alPulsar = function (evento) {
        var boton = evento.target.closest('button[data-pagina]');
        if (!boton || boton.disabled) return;
        this.pagina = parseInt(boton.getAttribute('data-pagina'), 10);
        this.actualizar();
        // Si el inicio de la tabla quedó fuera de la vista, se sube hasta él.
        var arriba = this.tabla.getBoundingClientRect().top;
        if (arriba < 0) this.tabla.scrollIntoView({ behavior: 'smooth', block: 'start' });
        var activo = this.contenedor.querySelector('[aria-current="page"]');
        if (activo) activo.focus({ preventScroll: true });
    };

    function iniciar() {
        document.querySelectorAll('table[data-paginar]').forEach(function (tabla, i) {
            if (!tabla.paginador) tabla.paginador = new Paginador(tabla, i);
        });
    }

    // Al girar el teléfono o cambiar el ancho de la ventana se vuelve a dibujar con el formato que corresponde.
    function redibujar() {
        document.querySelectorAll('table[data-paginar]').forEach(function (tabla) {
            if (tabla.paginador) tabla.paginador.actualizar();
        });
    }
    if (angosta.addEventListener) angosta.addEventListener('change', redibujar);
    else if (angosta.addListener) angosta.addListener(redibujar);

    window.PaginacionTablas = { iniciar: iniciar };
    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', iniciar);
    } else {
        iniciar();
    }
})();
