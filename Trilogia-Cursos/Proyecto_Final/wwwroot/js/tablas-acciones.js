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
                new MutationObserver(function () { marcarFilas(tabla, columna); })
                    .observe(tabla, { childList: true, subtree: true });
            }
            return;
        }
    }

    function iniciar(raiz) {
        var tablas = (raiz || document).querySelectorAll('table');
        for (var i = 0; i < tablas.length; i++) preparar(tablas[i]);
    }

    window.TablasAcciones = { iniciar: iniciar };
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', function () { iniciar(); });
    else iniciar();
})();
