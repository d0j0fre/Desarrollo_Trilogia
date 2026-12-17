using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Proyecto_Final.Models.Store;
using Proyecto_Final.Services;
using Proyecto_Final.Validation;

namespace Proyecto_Final.Controllers
{
    public class CartController : Controller
    {
        private readonly StoreDbService _storeDbService;
        private readonly EmailService _emailService;
        private readonly PromotionsDbService _promotions;
        private readonly IComboDbService _combos;
        private readonly ICrossSellService _crossSell;
        private readonly ILogger<CartController> _logger;

        public CartController(
            StoreDbService storeDbService,
            EmailService emailService,
            PromotionsDbService promotions,
            IComboDbService combos,
            ICrossSellService crossSell,
            ILogger<CartController> logger)
        {
            _storeDbService = storeDbService;
            _emailService = emailService;
            _promotions = promotions;
            _combos = combos;
            _crossSell = crossSell;
            _logger = logger;
        }

        public async Task<IActionResult> Index()
        {
            var solicitado = GetCartItems();
            var cart = await BuildCartViewModelAsync();
            var faltantes = DescribeStockShortages(solicitado, cart.Items);
            if (faltantes.Count > 0)
            {
                TempData["ErrorMessage"] = StockShortageMessage(faltantes);
            }

            return View(cart);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Add(int productoId, int cantidad = 1, string? returnUrl = null)
        {
            var product = await _storeDbService.GetStoreProductByIdAsync(productoId);
            if (product is null)
            {
                if (!EsPeticionEnSegundoPlano()) return NotFound();
                TempData["ErrorMessage"] = "Este producto ya no está disponible en la tienda.";
                return ResultadoAgregar(null);
            }

            var items = GetCartItems();
            var item = items.FirstOrDefault(x => x.ProductoId == productoId);
            var solicitado = Math.Max(cantidad, 1);
            if (item is not null) solicitado += item.Cantidad;
            if (item is null)
            {
                items.Add(new CartItemViewModel
                {
                    ItemType = CartItemTypes.Product,
                    ProductoId = product.ProductoId,
                    Nombre = product.Nombre,
                    Categoria = product.Categoria,
                    Descripcion = product.Descripcion,
                    Precio = product.Precio,
                    StockDisponible = product.Stock,
                    Cantidad = Math.Min(Math.Max(cantidad, 1), Math.Max(product.Stock, 1)),
                    ImagenUrl = product.ImagenUrl
                });
            }
            else
            {
                item.StockDisponible = product.Stock;
                item.Precio = product.Precio;
                item.Cantidad = Math.Min(item.Cantidad + Math.Max(cantidad, 1), Math.Max(product.Stock, 1));
            }

            SaveCartItems(items);
            var enCarrito = items.First(x => x.ProductoId == productoId && x.ItemType != CartItemTypes.Combo).Cantidad;
            if (enCarrito < solicitado || (product.Stock <= 0 && enCarrito > 0))
            {
                TempData["WarningMessage"] = MensajeAjusteStock(product.Nombre, product.Stock, enCarrito);
            }
            else
            {
                TempData["LoginSuccess"] = $"{product.Nombre} fue agregado al carrito.";
            }
            return ResultadoAgregar(returnUrl);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddCombo(int comboId, int cantidad = 1, string? returnUrl = null, CancellationToken cancellationToken = default)
        {
            var combo = await _combos.GetStoreComboAsync(comboId, cancellationToken);
            if (combo is null || !combo.Disponible)
            {
                // M-05: el formulario de la tienda recibe un mensaje que dice qué producto del combo falta
                // (antes: página 404 en blanco o un JSON genérico).
                TempData["ErrorMessage"] = await ExplicarComboNoDisponibleAsync(comboId, cancellationToken);
                return EsPeticionEnSegundoPlano() ? ResultadoAgregar(null) : RedirectToAction("Shop", "Home");
            }

            var items = GetCartItems();
            var item = items.FirstOrDefault(candidate =>
                candidate.ItemType == CartItemTypes.Combo && candidate.ComboId == comboId);
            var solicitadoCombo = Math.Max(cantidad, 1) + (item?.Cantidad ?? 0);
            if (item is null)
            {
                items.Add(new CartItemViewModel
                {
                    ItemType = CartItemTypes.Combo,
                    ComboId = combo.ComboId,
                    Nombre = combo.Nombre,
                    Categoria = "Combo",
                    Descripcion = combo.Descripcion,
                    Precio = combo.Precio,
                    StockDisponible = combo.StockDisponible,
                    Cantidad = Math.Min(Math.Max(cantidad, 1), combo.StockDisponible),
                    ImagenUrl = combo.ImagenUrl
                });
            }
            else
            {
                item.StockDisponible = combo.StockDisponible;
                item.Precio = combo.Precio;
                item.Cantidad = Math.Min(item.Cantidad + Math.Max(cantidad, 1), combo.StockDisponible);
            }

            SaveCartItems(items);
            var comboEnCarrito = items.First(x => x.ItemType == CartItemTypes.Combo && x.ComboId == comboId).Cantidad;
            if (comboEnCarrito < solicitadoCombo)
            {
                TempData["WarningMessage"] = MensajeAjusteStock(combo.Nombre, combo.StockDisponible, comboEnCarrito);
            }
            else
            {
                TempData["LoginSuccess"] = $"{combo.Nombre} fue agregado al carrito.";
            }
            return ResultadoAgregar(returnUrl);
        }

        /// <summary>Unidades en el carrito, para refrescar el contador del encabezado.</summary>
        [HttpGet]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public IActionResult Count() => Json(new { total = CartSession.CountUnits(HttpContext.Session) });

        // Agregar no interrumpe la compra: la tienda (cart.js) recibe el resultado y el cliente sigue en la
        // misma página. Sin JavaScript se vuelve a la página de origen, o al carrito si no se indicó.
        private IActionResult ResultadoAgregar(string? returnUrl)
        {
            if (!EsPeticionEnSegundoPlano())
            {
                return Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl) : RedirectToAction(nameof(Index));
            }

            // Leer el aviso aquí lo consume: no vuelve a salir en la siguiente página.
            var error = TempData["ErrorMessage"] as string;
            var ajuste = TempData["WarningMessage"] as string;
            var agregado = TempData["LoginSuccess"] as string;
            return Json(new
            {
                level = error is not null ? "error" : ajuste is not null ? "warning" : "success",
                message = error ?? ajuste ?? agregado,
                total = CartSession.CountUnits(HttpContext.Session)
            });
        }

        private bool EsPeticionEnSegundoPlano() =>
            string.Equals(Request.Headers.XRequestedWith, "XMLHttpRequest", StringComparison.OrdinalIgnoreCase);

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Update(
            int productoId,
            int cantidad,
            string? itemType = null,
            int? comboId = null,
            CancellationToken cancellationToken = default)
        {
            var items = GetCartItems();
            var isCombo = string.Equals(itemType, CartItemTypes.Combo, StringComparison.Ordinal);
            var item = items.FirstOrDefault(candidate => isCombo
                ? candidate.ItemType == CartItemTypes.Combo && candidate.ComboId == comboId
                : candidate.ItemType != CartItemTypes.Combo && candidate.ProductoId == productoId);
            if (item is null)
                return RedirectToAction(nameof(Index));

            if (cantidad <= 0)
            {
                items.Remove(item);
            }
            else
            {
                if (isCombo)
                {
                    var combo = comboId.HasValue
                        ? await _combos.GetStoreComboAsync(comboId.Value, cancellationToken)
                        : null;
                    if (combo is null || !combo.Disponible)
                    {
                        items.Remove(item);
                        TempData["ErrorMessage"] = comboId.HasValue
                            ? "Se quitó un combo del carrito. " + await ExplicarComboNoDisponibleAsync(comboId.Value, cancellationToken)
                            : "Un combo del carrito ya no está disponible.";
                    }
                    else
                    {
                        item.StockDisponible = combo.StockDisponible;
                        item.Precio = combo.Precio;
                        item.Cantidad = Math.Min(cantidad, combo.StockDisponible);
                        if (item.Cantidad < cantidad)
                        {
                            TempData["WarningMessage"] = MensajeAjusteStock(combo.Nombre, combo.StockDisponible, item.Cantidad);
                        }
                    }
                }
                else
                {
                    var product = await _storeDbService.GetStoreProductByIdAsync(productoId, cancellationToken);
                    if (product is null)
                    {
                        items.Remove(item);
                        TempData["LoginSuccess"] = "Un producto del carrito ya no está disponible.";
                    }
                    else
                    {
                        item.StockDisponible = product.Stock;
                        item.Precio = product.Precio;
                        item.Cantidad = Math.Min(cantidad, Math.Max(product.Stock, 1));
                        if (item.Cantidad < cantidad || (product.Stock <= 0 && item.Cantidad > 0))
                        {
                            TempData["WarningMessage"] = MensajeAjusteStock(product.Nombre, product.Stock, item.Cantidad);
                        }
                    }
                }
            }

            SaveCartItems(items);
            return RedirectToAction(nameof(Index));
        }

        /// <summary>Aviso cuando la cantidad pedida se ajusta al stock disponible.</summary>
        // M-05: dice qué producto del combo no alcanza; si no se puede averiguar, el mensaje genérico.
        private async Task<string> ExplicarComboNoDisponibleAsync(int comboId, CancellationToken cancellationToken)
        {
            try
            {
                return ComboAvailability.Explain(await _combos.GetDetailAsync(comboId, cancellationToken));
            }
            catch (Exception exception)
            {
                _logger.LogWarning(exception, "No fue posible explicar por qué el combo {ComboId} no está disponible.", comboId);
                return ComboAvailability.GenericMessage;
            }
        }

        internal static string MensajeAjusteStock(string nombre, int stockDisponible, int cantidadFinal)
        {
            if (stockDisponible <= 0)
            {
                return $"{nombre} no tiene unidades disponibles por el momento. Revise el carrito antes de continuar.";
            }

            var unidades = stockDisponible == 1 ? "1 unidad disponible" : $"{stockDisponible} unidades disponibles";
            return $"Solo hay {unidades} de {nombre}; la cantidad en el carrito se ajustó a {cantidadFinal}.";
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Remove(int productoId, string? itemType = null, int? comboId = null)
        {
            var items = GetCartItems();
            var isCombo = string.Equals(itemType, CartItemTypes.Combo, StringComparison.Ordinal);
            items.RemoveAll(candidate => isCombo
                ? candidate.ItemType == CartItemTypes.Combo && candidate.ComboId == comboId
                : candidate.ItemType != CartItemTypes.Combo && candidate.ProductoId == productoId);
            SaveCartItems(items);
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> Checkout()
        {
            if (!IsLoggedIn())
            {
                TempData["LoginSuccess"] = "Debe iniciar sesión para finalizar la compra.";
                return RedirectToAction("Login", "Account", new { returnUrl = Url.Action(nameof(Checkout), "Cart") });
            }

            var solicitado = GetCartItems();
            var cart = await BuildCartViewModelAsync();
            var faltantes = DescribeStockShortages(solicitado, cart.Items);
            if (cart.Items.Count == 0)
            {
                if (faltantes.Count > 0)
                {
                    TempData["ErrorMessage"] = StockShortageMessage(faltantes);
                    return RedirectToAction(nameof(Index));
                }

                TempData["LoginSuccess"] = "Su carrito está vacío.";
                return RedirectToAction(nameof(Index));
            }

            var model = new CheckoutViewModel
            {
                OperationToken = Guid.NewGuid(),
                Cart = cart,
                CorreoElectronico = HttpContext.Session.GetString("UserEmail"),
                TipoEntrega = DeliveryTypes.HomeDelivery,
                MetodoPago = PaymentMethodNames.CashOnDelivery
            };

            // BUG-12-03: el carrito se ajustó al stock actual; se avisa antes de pagar.
            if (faltantes.Count > 0)
            {
                ModelState.AddModelError(string.Empty, StockShortageMessage(faltantes));
            }

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Checkout(CheckoutViewModel model)
        {
            // BUG-12-03: lo que el cliente pidió, antes de ajustar el carrito al stock actual.
            var solicitado = GetCartItems();
            model.Cart = await BuildCartViewModelAsync();
            model.TipoEntrega = DeliveryTypes.Normalize(model.TipoEntrega);
            var retiro = DeliveryTypes.IsPickup(model.TipoEntrega);
            model.Identificacion = CostaRicanIdentificationAttribute.Normalize(model.Identificacion);

            model.MetodoPago = string.IsNullOrWhiteSpace(model.MetodoPago)
                ? PaymentMethodNames.CashOnDelivery
                : model.MetodoPago.Trim();

            model.ReferenciaPago = string.IsNullOrWhiteSpace(model.ReferenciaPago)
                ? null
                : model.ReferenciaPago.Trim();

            if (!IsLoggedIn())
            {
                TempData["LoginSuccess"] =
                    "Debe iniciar sesión para finalizar la compra.";

                return RedirectToAction(
                    "Login",
                    "Account",
                    new
                    {
                        returnUrl = Url.Action(nameof(Checkout), "Cart")
                    });
            }

            // CU-122-07: si el stock se agotó mientras el carrito estaba abierto, no se crea
            // el pedido con menos unidades sin avisar; el carrito queda ajustado al stock.
            var faltantes = DescribeStockShortages(solicitado, model.Cart.Items);
            if (faltantes.Count > 0)
            {
                var mensaje = StockShortageMessage(faltantes);
                _logger.LogInformation("Checkout detenido por falta de stock para el usuario {UserId}.", HttpContext.Session.GetInt32("UserId"));

                if (model.Cart.Items.Count == 0)
                {
                    TempData["ErrorMessage"] = mensaje;
                    return RedirectToAction(nameof(Index));
                }

                ModelState.AddModelError(string.Empty, mensaje);
                return InvalidCheckout(model);
            }

            if (model.Cart.Items.Count == 0)
            {
                TempData["LoginSuccess"] = "Su carrito está vacío.";
                return RedirectToAction(nameof(Index));
            }

            // Retiro en local: no hace falta dirección; se ignoran los campos de envío.
            if (retiro)
            {
                model.Provincia = model.Canton = model.Distrito = model.DireccionDetalle = null;
                foreach (var campo in new[] { nameof(model.Provincia), nameof(model.Canton), nameof(model.Distrito), nameof(model.DireccionDetalle) })
                {
                    ModelState.Remove(campo);
                }
            }

            if (!retiro && string.IsNullOrWhiteSpace(model.Provincia))
            {
                ModelState.AddModelError(
                    nameof(model.Provincia),
                    "La provincia es obligatoria.");
            }

            if (!retiro && string.IsNullOrWhiteSpace(model.Canton))
            {
                ModelState.AddModelError(
                    nameof(model.Canton),
                    "El cantón es obligatorio.");
            }

            if (!retiro && string.IsNullOrWhiteSpace(model.Distrito))
            {
                ModelState.AddModelError(
                    nameof(model.Distrito),
                    "El distrito es obligatorio.");
            }

            if (!retiro && string.IsNullOrWhiteSpace(model.DireccionDetalle))
            {
                ModelState.AddModelError(
                    nameof(model.DireccionDetalle),
                    "La dirección es obligatoria.");
            }

            if (string.IsNullOrWhiteSpace(model.Identificacion))
            {
                ModelState.AddModelError(
                    nameof(model.Identificacion),
                    "La identificación es obligatoria.");
            }

            if (!PaymentMethodNames.IsStoreOption(model.MetodoPago))
            {
                ModelState.AddModelError(
                    nameof(model.MetodoPago),
                    "Seleccione un método de pago válido.");
            }

            model.CorreoElectronico =
                string.IsNullOrWhiteSpace(model.CorreoElectronico)
                    ? HttpContext.Session.GetString("UserEmail")
                    : model.CorreoElectronico.Trim();

            if (string.IsNullOrWhiteSpace(model.CorreoElectronico))
            {
                ModelState.AddModelError(
                    nameof(model.CorreoElectronico),
                    "No se encontró un correo electrónico para enviar el comprobante.");
            }

            model.DireccionEntrega = retiro
                ? DeliveryTypes.StorePickupAddress
                : $"{model.Pais}, {model.Provincia}, {model.Canton}, " +
                  $"{model.Distrito}. {model.DireccionDetalle}";

            if (model.OperationToken == Guid.Empty)
            {
                ModelState.AddModelError(string.Empty, "El intento de compra expiró. Recargue el checkout e intente nuevamente.");
            }

            if (!ModelState.IsValid)
            {
                return InvalidCheckout(model);
            }

            try
            {
                var usuarioId =
                    HttpContext.Session.GetInt32("UserId") ?? 0;

                var order = await _storeDbService.CreateOrderWithPromotionsAsync(
                    usuarioId,
                    model,
                    model.Cart.Items,
                    HttpContext.RequestAborted);

                // G3-15: los datos para facturar quedan con el pedido. El pedido ya existe:
                // si este guardado falla se registra y la compra sigue confirmada.
                try
                {
                    await _storeDbService.SaveOrderCustomerDataAsync(order.PedidoId, usuarioId, model, HttpContext.RequestAborted);
                }
                catch (Exception exception)
                {
                    _logger.LogWarning(exception, "No se guardaron los datos del cliente del pedido {PedidoId}.", order.PedidoId);
                }

                var confirmedItems = order.Items.Concat(order.Gifts).ToList();

                var confirmacion = new OrderConfirmationViewModel
                {
                    PedidoId = order.PedidoId,
                    TipoEntrega = model.TipoEntrega,
                    DireccionEntrega = model.DireccionEntrega,
                    Subtotal = order.Subtotal,
                    Impuesto = order.Impuesto,
                    Total = order.Total,
                    Items = confirmedItems
                };

                // Un correo vacío del formulario ("") no es null: se cae al correo de la sesión.
                var destinatario = !string.IsNullOrWhiteSpace(model.CorreoElectronico)
                    ? model.CorreoElectronico.Trim()
                    : HttpContext.Session.GetString("UserEmail") ?? string.Empty;

                var cliente =
                    HttpContext.Session.GetString("UserFullName")
                    ?? "Cliente";

                try
                {
                    _emailService.SendOrderReceipt(
                        destinatario,
                        cliente,
                        order.PedidoId,
                        model,
                        confirmedItems,
                        order.Total,
                        confirmedItems.Sum(item => item.MontoDescuento));
                }
                catch (Exception exception)
                {
                    // El pedido ya fue confirmado de forma atómica en SQL. SMTP es un efecto
                    // secundario y no debe convertir una compra confirmada en un aparente fallo.
                    _logger.LogWarning(exception, "No fue posible enviar el comprobante del pedido {PedidoId}.", order.PedidoId);
                    TempData["ErrorMessage"] = "El pedido fue confirmado, pero no fue posible enviar el comprobante por correo.";
                }

                HttpContext.Session.Remove(CartSession.Key);

                TempData["OrderConfirmation"] =
                    JsonSerializer.Serialize(confirmacion);

                TempData["LoginSuccess"] =
                    $"Pedido #{order.PedidoId} creado correctamente.";

                return RedirectToAction(nameof(Confirmation));
            }
            catch (SqlException ex)
                when (ex.Number is 51106 or 51107 or 53101 or 54615 or 54616)
            {
                _logger.LogWarning(ex, "El checkout fue rechazado por falta de inventario para el usuario {UserId}.", HttpContext.Session.GetInt32("UserId"));
                ModelState.AddModelError(
                    string.Empty,
                    "No hay stock suficiente para completar el pedido. " +
                    "Revise el carrito e intente nuevamente.");

                return InvalidCheckout(model);
            }
            catch (Exception exception)
            {
                return ServiceUnavailable(exception);
            }
        }

        [HttpGet]
        public IActionResult Confirmation()
        {
            if (TempData["OrderConfirmation"] is not string raw || string.IsNullOrWhiteSpace(raw))
                return RedirectToAction(nameof(Index));

            var model = JsonSerializer.Deserialize<OrderConfirmationViewModel>(raw);
            return View(model ?? new OrderConfirmationViewModel());
        }

        /// <summary>
        /// BUG-12-03: compara lo que el cliente pidió con el carrito ajustado al stock actual y
        /// describe cada línea que ya no se puede despachar completa.
        /// </summary>
        public static IReadOnlyList<string> DescribeStockShortages(
            IEnumerable<CartItemViewModel> solicitado,
            IEnumerable<CartItemViewModel> disponible)
        {
            static string Clave(CartItemViewModel item) => item.ItemType == CartItemTypes.Combo
                ? $"{CartItemTypes.Combo}:{item.ComboId}"
                : $"{CartItemTypes.Product}:{item.ProductoId}";

            var cantidades = disponible
                .GroupBy(Clave)
                .ToDictionary(grupo => grupo.Key, grupo => grupo.Sum(item => item.Cantidad));

            return solicitado
                .Where(item => item.Cantidad > 0)
                .GroupBy(Clave)
                .Select(grupo => new
                {
                    Nombre = grupo.First().Nombre,
                    Pedido = grupo.Sum(item => item.Cantidad),
                    Disponible = cantidades.TryGetValue(grupo.Key, out var cantidad) ? cantidad : 0
                })
                .Where(linea => linea.Disponible < linea.Pedido)
                .Select(linea => linea.Disponible == 0
                    ? $"{linea.Nombre} (pidió {linea.Pedido}, ya no hay unidades disponibles)"
                    : $"{linea.Nombre} (pidió {linea.Pedido}, solo hay {linea.Disponible} disponibles)")
                .ToList();
        }

        private static string StockShortageMessage(IEnumerable<string> faltantes) =>
            "No hay stock suficiente para completar el pedido: " +
            string.Join("; ", faltantes) +
            ". El carrito se ajustó a las unidades disponibles; revíselo antes de finalizar la compra.";

        private bool IsLoggedIn() =>!string.IsNullOrWhiteSpace(HttpContext.Session.GetString("UserEmail"));

        private ViewResult InvalidCheckout(CheckoutViewModel model)
        {
            Response.StatusCode = StatusCodes.Status422UnprocessableEntity;
            return View(model);
        }

        private ViewResult ServiceUnavailable(Exception exception)
        {
            var traceId = HttpContext.TraceIdentifier;
            _logger.LogError(exception, "Falla técnica durante checkout para usuario {UserId}. TraceId {TraceId}", HttpContext.Session.GetInt32("UserId"), traceId);
            Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            ViewData["TraceId"] = traceId;
            ViewData["VolverTexto"] = "el carrito"; ViewData["VolverControlador"] = "Cart";
            return View("ServiceUnavailable");
        }

        // CU-173 — arma el carrito y aplica automáticamente las promociones vigentes.
        private async Task<CartViewModel> BuildCartViewModelAsync()
        {
            var items = await RefreshCartItemsAsync(GetCartItems());
            SaveCartItems(items);
            var cart = new CartViewModel { Items = items };
            if (items.Count == 0) return cart;

            // Mejor esfuerzo: si el motor de promociones falla, se muestra el carrito sin promociones.
            try
            {
                var usuarioId = HttpContext.Session.GetInt32("UserId") ?? 0;
                var segmento = await _storeDbService.GetUserSegmentAsync(usuarioId, HttpContext.RequestAborted);
                var vigentes = await _promotions.GetActivePromotionsAsync(segmento);
                var resultado = PromotionEngine.Apply(
                    cart.Items.Where(item => item.ItemType == CartItemTypes.Product).ToList(),
                    vigentes);
                cart.Regalias = resultado.Gifts;
            }
            catch (Exception exception)
            {
                _logger.LogWarning(exception, "No fue posible calcular las promociones para presentar el carrito.");
                foreach (var it in cart.Items) { it.MontoDescuento = 0; it.PromocionNombre = null; }
                cart.Regalias.Clear();
            }

            try
            {
                var productIds = cart.Items
                    .Where(item => item.ItemType == CartItemTypes.Product && item.ProductoId > 0)
                    .Select(item => item.ProductoId)
                    .ToHashSet();
                cart.Recomendaciones = await _crossSell.GetSuggestionsAsync(
                    HttpContext.Session.GetInt32("UserId"), productIds, HttpContext.RequestAborted);
            }
            catch (Exception exception)
            {
                _logger.LogWarning(exception, "No fue posible calcular recomendaciones de venta cruzada.");
                cart.Recomendaciones = [];
            }
            return cart;
        }

        private async Task<List<CartItemViewModel>> RefreshCartItemsAsync(List<CartItemViewModel> items)
        {
            var refreshed = new List<CartItemViewModel>();
            foreach (var item in items.Where(item => item.Cantidad > 0))
            {
                if (item.ItemType == CartItemTypes.Combo && item.ComboId.HasValue)
                {
                    var combo = await _combos.GetStoreComboAsync(item.ComboId.Value, HttpContext.RequestAborted);
                    if (combo is null || !combo.Disponible)
                    {
                        continue;
                    }

                    refreshed.Add(new CartItemViewModel
                    {
                        ItemType = CartItemTypes.Combo,
                        ComboId = combo.ComboId,
                        Nombre = combo.Nombre,
                        Categoria = "Combo",
                        Descripcion = combo.Descripcion,
                        Precio = combo.Precio,
                        StockDisponible = combo.StockDisponible,
                        Cantidad = Math.Min(item.Cantidad, combo.StockDisponible),
                        ImagenUrl = combo.ImagenUrl
                    });
                    continue;
                }

                if (item.ProductoId <= 0)
                {
                    continue;
                }

                var product = await _storeDbService.GetStoreProductByIdAsync(item.ProductoId, HttpContext.RequestAborted);
                if (product is null || product.Stock <= 0) continue;
                refreshed.Add(new CartItemViewModel
                {
                    ItemType = CartItemTypes.Product,
                    ProductoId = product.ProductoId,
                    Nombre = product.Nombre,
                    Categoria = product.Categoria,
                    Descripcion = product.Descripcion,
                    Precio = product.Precio,
                    StockDisponible = product.Stock,
                    Cantidad = Math.Min(item.Cantidad, product.Stock),
                    ImagenUrl = product.ImagenUrl
                });
            }
            return refreshed;
        }

        private List<CartItemViewModel> GetCartItems() => CartSession.Read(HttpContext.Session);

        private void SaveCartItems(List<CartItemViewModel> items) => CartSession.Save(HttpContext.Session, items);
    }
}

