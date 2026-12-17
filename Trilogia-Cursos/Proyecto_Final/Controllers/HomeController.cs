using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.Data.SqlClient;
using System.Diagnostics;
using Proyecto_Final.Models;
using Proyecto_Final.Models.Store;
using Proyecto_Final.Services;

namespace Proyecto_Final.Controllers
{
    public class HomeController : Controller
    {
        private readonly AdminDbService _adminDbService;
        private readonly StoreDbService _storeDbService;
        private readonly EmailService _emailService;
        private readonly IComboDbService _combos;
        private readonly ILogger<HomeController> _logger;

        public HomeController(
            AdminDbService adminDbService,
            StoreDbService storeDbService,
            EmailService emailService,
            IComboDbService combos,
            ILogger<HomeController> logger)
        {
            _adminDbService = adminDbService;
            _storeDbService = storeDbService;
            _emailService = emailService;
            _combos = combos;
            _logger = logger;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var model = new HomeFeaturedViewModel
            {
                ProductosDestacados = await _adminDbService.GetFeaturedProductsAsync(4)
            };
            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> Shop(string? categoria, string? buscar)
        {
            var cancellationToken = HttpContext.RequestAborted;
            var categorias = await _adminDbService.GetStoreCategoriesAsync(cancellationToken);
            var productos = await _adminDbService.GetStoreProductsAsync(categoria, buscar, cancellationToken);

            var model = new ShopViewModel
            {
                Categoria = categoria,
                Buscar = buscar,
                Categorias = categorias,
                Productos = productos,
                Titulo = string.IsNullOrWhiteSpace(categoria) ? "Tienda" : $"Tienda - {categoria}"
            };

            try
            {
                model.Combos = (await _combos.GetStoreCombosAsync(buscar, cancellationToken)).ToList();
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                _logger.LogWarning(exception, "No fue posible cargar combos en la tienda. Solicitud {TraceId}.", HttpContext.TraceIdentifier);
            }

            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> ComboDetail(int id, CancellationToken cancellationToken)
        {
            try
            {
                var combo = await _combos.GetStoreComboAsync(id, cancellationToken);
                if (combo is not null)
                {
                    return View(combo);
                }
            }
            catch (Exception exception)
            {
                _logger.LogWarning(exception, "No fue posible cargar el combo {ComboId} en tienda.", id);
            }

            TempData["ErrorMessage"] = "El combo solicitado no está disponible.";
            return RedirectToAction(nameof(Shop));
        }

        [HttpGet]
        public async Task<IActionResult> Detail(int id)
        {
            var producto = await _storeDbService.GetStoreProductByIdAsync(id);

            if (producto == null)
            {
                TempData["ErrorMessage"] = "El producto solicitado no está disponible.";
                return RedirectToAction(nameof(Shop));
            }

            return View(producto);
        }

        [HttpGet]
        public IActionResult Contact()
        {
            return View(new ContactViewModel
            {
                Nombre = string.Empty,
                Correo = string.Empty,
                Asunto = string.Empty,
                Mensaje = string.Empty
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Contact(ContactViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            try
            {
                await _adminDbService.CreateConsultationAsync(
                    model.Nombre,
                    model.Correo,
                    model.Asunto,
                    model.Mensaje);

                string asunto = $"Consulta Web - {model.Asunto}";

                string contenido = EmailTemplateBuilder.BuildContactNotificationEmail(
                    model.Nombre,
                    model.Correo,
                    model.Asunto,
                    model.Mensaje);

                try
                {
                    _emailService.SendEmail(
                        model.Correo,
                        $"Recibimos su consulta - {model.Asunto}",
                        EmailTemplateBuilder.BuildContactConfirmationEmail(model.Nombre, model.Asunto, model.Mensaje));
                }
                catch (Exception exception)
                {
                    _logger.LogWarning(exception, "La consulta se guardó, pero no se pudo notificar por correo. Solicitud {TraceId}.", HttpContext.TraceIdentifier);
                    TempData["ErrorMessage"] = "La consulta fue guardada, pero no fue posible enviar la notificación por correo.";
                    return RedirectToAction(nameof(Contact));
                }

                try
                {
                    _emailService.SendEmail(
                        "p13972127@gmail.com",
                        asunto,
                        contenido);
                }
                catch (Exception exception)
                {
                    _logger.LogWarning(exception, "No se pudo enviar el aviso interno de la consulta. Solicitud {TraceId}.", HttpContext.TraceIdentifier);
                }

                TempData["SuccessMessage"] = "Se guardó correctamente. Le enviamos un correo de confirmación con el resumen de su consulta.";
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "No se pudo registrar la consulta. Solicitud {TraceId}.", HttpContext.TraceIdentifier);
                TempData["ErrorMessage"] = "No fue posible registrar la consulta en este momento. Intente nuevamente.";
            }

            return RedirectToAction(nameof(Contact));
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        // Sin restricción de verbo: UseExceptionHandler re-ejecuta esta acción con el método de la
        // solicitud original; con [HttpGet] un fallo en un POST terminaba en HTTP 405.
        public IActionResult Error()
        {
            var traceId = Activity.Current?.Id ?? HttpContext.TraceIdentifier;
            var failure = HttpContext.Features.Get<IExceptionHandlerPathFeature>();
            var exception = failure?.Error ?? HttpContext.Features.Get<IExceptionHandlerFeature>()?.Error;
            Response.StatusCode = exception is SqlException { IsTransient: true }
                ? StatusCodes.Status503ServiceUnavailable
                : StatusCodes.Status500InternalServerError;
            _logger.LogError(exception, "Solicitud no controlada. Ruta {Path}. Solicitud {TraceId}.",
                failure?.Path ?? HttpContext.Request.Path.Value, traceId);
            return View(new ErrorViewModel { RequestId = traceId });
        }
    }
}
