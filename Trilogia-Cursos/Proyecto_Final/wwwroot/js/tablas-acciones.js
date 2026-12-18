// Columna "Acciones" de las tablas: un solo estándar en todo el sistema.
// Marca con .col-acciones el encabezado "Acciones" y las celdas de esa misma columna para que el CSS
// (css/tablas-acciones.css) centre el título y los botones, sin importar las clases de cada vista.
(function () {
    'use strict';

    var ETIQUETA = /^acci[oó]n(es)?$/i;

    function inicioLogico(celdas, indice) {
        var inicio = 0;
        for (var i = 0; i < indice; i++) inicio += celdas[i].colSpan || 1;
        return inicio;
    }

    function celdaEnColumna(fila, columna) {
        var posicion = 0;
        for (var i = 0; i < fila.cells.length; i++) {
            var celda = fila.cells[i];
            if (posicion === columna) return (celda.colSpan || 1) === 1 ? celda : null;
            posicion += celda.colSpan || 1;
            if (posicion > columna) return null;
        }
        return null;
    }

    function marcarFilas(tabla, columna) {
        for (var b = 0; b < tabla.tBodies.length; b++) {
            var filas = tabla.tBodies[b].rows;
            for (var f = 0; f < filas.length; f++) {
                var celda = celdaEnColumna(filas[f], columna);
                if (celda && !celda.classList.contains('col-acciones')) celda.classList.add('col-acciones');
            }
        }
    }

    // Fondo opaco real de una celda (la primera capa con color sólido hacia arriba), para que la columna
    // fija tape el contenido que pasa por debajo al desplazar la tabla.
    function fondoOpaco(elemento) {
        for (var el = elemento; el && el.nodeType === 1; el = el.parentElement) {
            var color = getComputedStyle(el).backgroundColor;
            var m = /rgba?\(([^)]+)\)/.exec(color || '');
            if (!m) continue;
            var partes = m[1].split(',');
            var alfa = partes.length > 3 ? parseFloat(partes[3]) : 1;
            if (alfa >= 0.9) return color;
        }
        return '#ffffff';
    }

    function cajaDe(tabla) {
        for (var el = tabla.parentElement; el && el !== document.body; el = el.parentElement) {
            var ox = getComputedStyle(el).overflowX;
            if (ox === 'auto' || ox === 'scroll') return el;
        }
        return null;
    }

    // Si la tabla es más ancha que su caja (se desplaza a los lados), la columna Acciones queda fija a la
    // derecha para que los botones siempre estén a la vista. En celulares se deja desplazar normal.
    function revisarDesborde() {
        var tablas = document.querySelectorAll('table[data-col-acciones]');
        for (var i = 0; i < tablas.length; i++) {
            var tabla = tablas[i];
            var caja = cajaDe(tabla);
            var fija = !!caja && window.innerWidth >= 768 && caja.scrollWidth > caja.clientWidth + 1;
            if (fija && !tabla.classList.contains('tabla-acciones-fija')) {
                var th = tabla.querySelector('th.col-acciones');
                var td = tabla.querySelector('td.col-acciones');
                if (th) tabla.style.setProperty('--acciones-fondo-th', fondoOpaco(th));
                if (td) tabla.style.setProperty('--acciones-fondo', fondoOpaco(td));
            }
            tabla.classList.toggle('tabla-acciones-fija', fija);
        }
    }

    var pendiente = null;
    function programarRevision() {
        if (pendiente) return;
        pendiente = (window.requestAnimationFrame || setTimeout)(function () { pendiente = null; revisarDesborde(); });
    }

    function preparar(tabla) {
        if (!tabla.tHead || !tabla.tHead.rows.length || tabla.hasAttribute('data-col-acciones')) return;
        var encabezados = tabla.tHead.rows[tabla.tHead.rows.length - 1].cells;
        for (var i = 0; i < encabezados.length; i++) {
            if (!ETIQUETA.test(encabezados[i].textContent.trim())) continue;
            var columna = inicioLogico(encabezados, i);
            encabezados[i].classList.add('col-acciones');
            tabla.setAttribute('data-col-acciones', String(columna));
            marcarFilas(tabla, columna);
            if (window.MutationObserver) {
                new MutationObserver(function () { marcarFilas(tabla, columna); programarRevision(); })
                    .observe(tabla, { childList: true, subtree: true });
            }
            return;
        }
    }

    function iniciar(raiz) {
        var tablas = (raiz || document).querySelectorAll('table');
        for (var i = 0; i < tablas.length; i++) preparar(tablas[i]);
        programarRevision();
    }

    window.addEventListener('resize', programarRevision);
    window.addEventListener('load', programarRevision);

    window.TablasAcciones = { iniciar: iniciar };
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', function () { iniciar(); });
    else iniciar();
})();
