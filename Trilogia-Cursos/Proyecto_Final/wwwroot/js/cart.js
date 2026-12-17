// Agregar al carrito sin salir de la página: envía el formulario en segundo plano, actualiza el
// contador del encabezado y confirma con un aviso. Sin JavaScript, el formulario se envía normal
// y el servidor devuelve al cliente a la misma página.
(function () {
    "use strict";

    var toast = document.getElementById("cartToast");
    if (!toast || !window.fetch || !window.FormData) return;

    var title = toast.querySelector("[data-cart-toast-title]");
    var message = toast.querySelector("[data-cart-toast-message]");
    var icon = toast.querySelector("[data-cart-toast-icon]");
    var icons = { success: "fa fa-check", warning: "fa fa-exclamation", error: "fa fa-times" };
    var titles = { success: "Agregado al carrito", warning: "Revise la cantidad", error: "No se pudo agregar" };
    var hideTimer = null;
    // El carrito vive en la sesión: los envíos van uno tras otro para que ninguno pise al anterior.
    var queue = Promise.resolve();

    function hideToast() {
        window.clearTimeout(hideTimer);
        toast.classList.remove("is-visible");
    }

    function scheduleHide() {
        window.clearTimeout(hideTimer);
        hideTimer = window.setTimeout(hideToast, 5000);
    }

    function showToast(level, text) {
        toast.setAttribute("data-level", level);
        icon.className = icons[level];
        title.textContent = titles[level];
        message.textContent = text;
        toast.classList.add("is-visible");
        scheduleHide();
    }

    function updateCount(total) {
        var label = total > 0 ? "Carrito: " + total + (total === 1 ? " artículo" : " artículos") : "Carrito";
        document.querySelectorAll("[data-cart-count]").forEach(function (badge) {
            badge.textContent = total > 99 ? "99+" : String(total);
            badge.hidden = total <= 0;
        });
        document.querySelectorAll("[data-cart-link]").forEach(function (link) {
            link.setAttribute("aria-label", label);
        });
    }

    function send(form) {
        return fetch(form.action, {
            method: "POST",
            body: new FormData(form),
            credentials: "same-origin",
            headers: { "X-Requested-With": "XMLHttpRequest" }
        }).then(function (response) {
            if (response.status === 400) throw new Error("La página estuvo abierta mucho tiempo. Recárguela e intente de nuevo.");
            if (!response.ok) throw new Error("");
            return response.json();
        }).then(function (result) {
            updateCount(result.total);
            showToast(result.level, result.message);
            return result.level !== "error";
        }).catch(function (error) {
            var own = error instanceof Error && error.name === "Error" && error.message;
            showToast("error", own ? error.message : "Revise su conexión e intente de nuevo.");
            return false;
        });
    }

    document.addEventListener("submit", function (event) {
        var form = event.target;
        if (!(form instanceof HTMLFormElement) || !form.hasAttribute("data-cart-add") || event.defaultPrevented) return;
        event.preventDefault();

        var button = form.querySelector("button[type=submit]");
        if (button.disabled) return;
        // Se guarda una sola vez: un segundo clic no debe tomar �Agregado� como texto original.
        if (!button.cartLabel) button.cartLabel = button.innerHTML;
        button.disabled = true;

        queue = queue.then(function () { return send(form); }).then(function (added) {
            button.disabled = false;
            if (!added) return;
            button.innerHTML = '<i class="fa fa-check mr-1" aria-hidden="true"></i>Agregado';
            button.classList.add("is-added");
            window.setTimeout(function () {
                button.innerHTML = button.cartLabel;
                button.classList.remove("is-added");
            }, 1200);
        });
    });

    toast.querySelector("[data-cart-toast-close]").addEventListener("click", hideToast);
    toast.addEventListener("mouseenter", function () { window.clearTimeout(hideTimer); });
    toast.addEventListener("mouseleave", scheduleHide);
    toast.addEventListener("focusin", function () { window.clearTimeout(hideTimer); });
    toast.addEventListener("focusout", scheduleHide);

    // Al volver con «Atrás» el navegador puede mostrar la página guardada, con el contador viejo.
    window.addEventListener("pageshow", function (event) {
        if (!event.persisted) return;
        fetch(toast.getAttribute("data-count-url"), { credentials: "same-origin", cache: "no-store" })
            .then(function (response) { return response.ok ? response.json() : null; })
            .then(function (result) { if (result) updateCount(result.total); })
            .catch(function () { });
    });
})();
