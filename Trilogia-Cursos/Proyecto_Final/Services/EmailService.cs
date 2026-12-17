using System.Net;
using System.Net.Mail;
using System.Text;
using Proyecto_Final.Models.Store;

using System.Globalization;

namespace Proyecto_Final.Services
{
    public class EmailService
    {
        private readonly IConfiguration _configuration;

        public EmailService(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        public void SendEmail(string destinatario, string asunto, string contenido)
            => SendEmail(destinatario, asunto, contenido, null, null);

        public void SendEmail(string destinatario, string asunto, string contenido, byte[]? adjunto, string? nombreAdjunto)
        {
            var host = _configuration.GetValue<string>("ConfiguracionCorreo:Host") ?? string.Empty;
            var puerto = _configuration.GetValue<int>("ConfiguracionCorreo:Puerto");
            var remitente = _configuration.GetValue<string>("ConfiguracionCorreo:Remitente") ?? string.Empty;
            var contrasenna = _configuration.GetValue<string>("ConfiguracionCorreo:Contrasenna") ?? string.Empty;

            if (string.IsNullOrWhiteSpace(host))
                throw new InvalidOperationException("El host del correo no esta configurado.");

            if (puerto <= 0)
                throw new InvalidOperationException("El puerto del correo no es valido.");

            if (string.IsNullOrWhiteSpace(remitente))
                throw new InvalidOperationException("El remitente del correo no esta configurado.");

            if (string.IsNullOrWhiteSpace(contrasenna))
                throw new InvalidOperationException("La contrasenna del correo no esta configurada.");

            if (string.IsNullOrWhiteSpace(destinatario))
                throw new InvalidOperationException("El destinatario del correo no esta indicado.");

            // Nombre visible del remitente (Gmail exige que la cuenta sea la autenticada; el nombre es libre).
            var nombreRemitente = _configuration.GetValue<string>("ConfiguracionCorreo:NombreRemitente");
            if (string.IsNullOrWhiteSpace(nombreRemitente)) nombreRemitente = "Licorera La Bodega";

            using var mensaje = new MailMessage
            {
                From = new MailAddress(remitente, nombreRemitente, Encoding.UTF8),
                Subject = asunto,
                SubjectEncoding = Encoding.UTF8,
                Body = contenido,
                BodyEncoding = Encoding.UTF8,
                IsBodyHtml = true
            };
            mensaje.To.Add(destinatario.Trim());
            if (adjunto is not null)
                mensaje.Attachments.Add(new Attachment(new MemoryStream(adjunto), nombreAdjunto ?? "documento.pdf", "application/pdf"));

            using var smtp = new SmtpClient(host, puerto)
            {
                Credentials = new NetworkCredential(remitente, contrasenna),
                EnableSsl = true,
                // Sin tiempo de espera propio, un servidor de correo caído deja la pantalla colgada 100 s.
                Timeout = 20000
            };

            // Solo para pruebas locales: deja el correo como .eml en una carpeta en lugar de enviarlo.
            var directorioRecogida = _configuration.GetValue<string>("ConfiguracionCorreo:DirectorioRecogida");
            if (!string.IsNullOrWhiteSpace(directorioRecogida))
            {
                Directory.CreateDirectory(directorioRecogida);
                smtp.DeliveryMethod = SmtpDeliveryMethod.SpecifiedPickupDirectory;
                smtp.PickupDirectoryLocation = directorioRecogida;
                smtp.EnableSsl = false;
            }

            smtp.Send(mensaje);
        }

        /// <summary>Estados de pedido que se avisan por correo al cliente (aprobación, rechazo y cancelación).</summary>
        public static bool ShouldNotifyOrderStatus(string? estadoAnterior, string? estadoNuevo) =>
            estadoNuevo is "Aprobado" or "Liberado" or "Rechazado" or "Cancelado"
            && !string.Equals(estadoAnterior?.Trim(), estadoNuevo, StringComparison.Ordinal);

        public static string OrderStatusSubject(string estado, int pedidoId) => estado switch
        {
            "Aprobado" or "Liberado" => $"Su pedido #{pedidoId} fue aprobado",
            "Rechazado" => $"Su pedido #{pedidoId} no pudo ser aprobado",
            "Cancelado" => $"Su pedido #{pedidoId} fue cancelado",
            _ => $"Actualización de su pedido #{pedidoId}"
        };

        /// <summary>Envía al cliente el aviso de aprobación, rechazo o cancelación de su pedido (con el motivo, si lo hay).</summary>
        public void SendOrderStatus(string destinatario, string cliente, int pedidoId, string estado, string? motivo)
        {
            var html = EmailTemplateBuilder.BuildOrderStatusEmail(
                cliente, pedidoId, estado, motivo,
                PublicSiteUrl.Build(_configuration, $"ClientPortal/Detail/{pedidoId}"));
            SendEmail(destinatario, OrderStatusSubject(estado, pedidoId), html);
        }

        public void SendOrderReceipt(
            string destinatario,
            string cliente,
            int pedidoId,
            CheckoutViewModel checkout,
            IReadOnlyCollection<CartItemViewModel> items,
            decimal totalConfirmado,
            decimal descuentoTotal)
        {
            var rutaPlantilla = Path.Combine(
                Directory.GetCurrentDirectory(),
                "EmailTemplates",
                "OrderReceipt.html");

            if (!File.Exists(rutaPlantilla))
            {
                throw new FileNotFoundException(
                    "No se encontró la plantilla del correo.",
                    rutaPlantilla);
            }

            var html = OrderReceiptHtmlBuilder.Build(
                File.ReadAllText(rutaPlantilla),
                cliente,
                pedidoId,
                checkout,
                items,
                totalConfirmado,
                descuentoTotal,
                CostaRicaClock.Now,
                // Enlace al pedido en la URL pública del sitio (nunca localhost); sin URL pública no se muestra el botón.
                PublicSiteUrl.Build(_configuration, $"ClientPortal/Detail/{pedidoId}"));

            SendEmail(
                destinatario,
                $"Confirmación del pedido #{pedidoId}",
                html);
        }
    }

    public static class OrderReceiptHtmlBuilder
    {
        private static readonly CultureInfo CostaRicaCulture = CultureInfo.GetCultureInfo("es-CR");

        public static string Build(
            string template,
            string cliente,
            int pedidoId,
            CheckoutViewModel checkout,
            IEnumerable<CartItemViewModel> items,
            decimal totalConfirmado,
            decimal descuentoTotal,
            DateTime fecha,
            string? linkPedido = null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(template);
            ArgumentNullException.ThrowIfNull(checkout);
            ArgumentNullException.ThrowIfNull(items);
            if (pedidoId <= 0 || totalConfirmado < 0 || descuentoTotal < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(totalConfirmado), "Los importes confirmados del pedido no son válidos.");
            }

            var orderItems = items.ToList();
            var products = new StringBuilder();
            foreach (var item in orderItems)
            {
                var lineDiscount = item.EsRegalo ? 0m : item.MontoDescuento;
                var lineTotal = item.EsRegalo ? 0m : item.SubtotalConDescuento;
                var displayedUnitPrice = item.EsRegalo || item.Cantidad <= 0
                    ? 0m
                    : item.Subtotal / item.Cantidad;
                var giftPromotion = string.IsNullOrWhiteSpace(item.PromocionNombre)
                    ? string.Empty
                    : $" · {item.PromocionNombre}";
                var description = item.EsRegalo
                    ? $"Regalo{giftPromotion}"
                    : lineDiscount > 0 ? $"Descuento: -{FormatCurrency(lineDiscount)}" : string.Empty;
                var name = item.ItemType == CartItemTypes.Combo ? $"Combo: {item.Nombre}" : item.Nombre;

                products.Append($"""
<tr style="border-bottom:1px solid #eeeeee">
    <td class="product" style="padding:14px">{Encode(name)}{(string.IsNullOrEmpty(description) ? string.Empty : $"<br/><small>{Encode(description)}</small>")}</td>
    <td class="qty" align="center" style="padding:14px">{item.Cantidad}</td>
    <td class="price" align="right" style="padding:14px">{FormatCurrency(displayedUnitPrice)}</td>
    <td class="subtotal" align="right" style="padding:14px">{FormatCurrency(lineTotal)}</td>
</tr>
""");
            }

            var subtotal = orderItems.Where(item => !item.EsRegalo).Sum(item => item.Subtotal);
            var discountSummary = descuentoTotal > 0
                ? $"<tr><td>Descuentos</td><td align=\"right\">-{FormatCurrency(descuentoTotal)}</td></tr>"
                : string.Empty;

            // El total confirmado por SQL ya incluye el IVA (0330): se muestra la diferencia con el subtotal menos
            // los descuentos, de modo que las filas del correo sumen al total que cobra la factura.
            var impuesto = totalConfirmado - (subtotal - descuentoTotal);
            var taxSummary = impuesto > 0.004m
                ? $"<tr><td>IVA (13 %)</td><td align=\"right\">{FormatCurrency(impuesto)}</td></tr>"
                : string.Empty;

            // Sin URL pública no se deja un botón roto (antes apuntaba a "#").
            var plantilla = string.IsNullOrWhiteSpace(linkPedido)
                ? System.Text.RegularExpressions.Regex.Replace(
                    template,
                    @"<a href=""\{\{LINK_PEDIDO\}\}""[^>]*>.*?</a>",
                    string.Empty,
                    System.Text.RegularExpressions.RegexOptions.Singleline)
                : template;

            return plantilla
                .Replace("{{IMPUESTO}}", taxSummary)
                .Replace("{{CLIENTE}}", Encode(cliente))
                .Replace("{{PEDIDO}}", Encode("#" + pedidoId))
                .Replace("{{FECHA}}", Encode(fecha.ToString("dd/MM/yyyy HH:mm", CostaRicaCulture)))
                .Replace("{{METODO_PAGO}}", Encode(PaymentMethodNames.Display(checkout.MetodoPago)))
                .Replace("{{TIPO_ENTREGA}}", Encode(checkout.TipoEntrega))
                .Replace("{{DIRECCION}}", Encode(checkout.DireccionEntrega))
                .Replace("{{PRODUCTOS}}", products.ToString())
                .Replace("{{SUBTOTAL}}", FormatCurrency(subtotal))
                .Replace("{{DESCUENTO}}", discountSummary)
                .Replace("{{ENVIO}}", FormatCurrency(0m))
                .Replace("{{TOTAL}}", FormatCurrency(totalConfirmado))
                .Replace("{{LINK_PEDIDO}}", WebUtility.HtmlEncode(linkPedido ?? string.Empty));
        }

        public static string FormatCurrency(decimal value) => $"₡{value.ToString("N2", CostaRicaCulture)}";

        private static string Encode(string? value) => WebUtility.HtmlEncode(value ?? string.Empty);
    }
}
