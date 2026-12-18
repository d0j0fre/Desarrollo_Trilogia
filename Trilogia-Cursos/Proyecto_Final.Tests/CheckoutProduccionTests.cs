using Proyecto_Final.Services;

namespace Proyecto_Final.Tests;

/// <summary>
/// Producción: el checkout ya no se presenta como "pago simulado". Los códigos guardados no cambian
/// (los valida sp_Store_CreateOrderWithPromotions), pero al cliente y al personal se les muestran nombres
/// reales. La tienda ofrece envío a domicilio o retiro en local, y Acciones sigue un solo estándar.
/// </summary>
public sealed class CheckoutProduccionTests
{
    [Theory]
    [InlineData("SINPE Móvil simulado", "SINPE Móvil")]
    [InlineData("Tarjeta demo", "Tarjeta (datáfono)")]
    [InlineData("Transferencia simulada", "Transferencia bancaria")]
    [InlineData("Efectivo contra entrega", "Efectivo contra entrega")]
    [InlineData("Crédito vendedor", "Pago contra entrega")]
    public void LosMetodosGuardadosSeMuestranConSuNombreReal(string guardado, string mostrado) =>
        Assert.Equal(mostrado, PaymentMethodNames.Display(guardado));

    [Theory]
    [InlineData("Confirmado simulado", "SINPE Móvil simulado", "Pendiente de verificación")]
    [InlineData("Confirmado simulado", "Transferencia simulada", "Pendiente de verificación")]
    [InlineData("Confirmado simulado", "Efectivo contra entrega", "Se cobra al entregar")]
    [InlineData("Confirmado simulado", "Tarjeta demo", "Se cobra al entregar")]
    [InlineData("Pendiente", "Crédito", "Pendiente")]
    [InlineData(null, "Crédito", "No registrado")]
    public void ElEstadoDePagoNoDiceSimulado(string? estado, string metodo, string mostrado) =>
        Assert.Equal(mostrado, PaymentMethodNames.DisplayStatus(estado, metodo));

    [Fact]
    public void LasOpcionesDeLaTiendaSonLasQueAceptaLaBaseYNingunaDiceSimulado()
    {
        var aceptadas = new[] { "Efectivo contra entrega", "SINPE Móvil simulado", "Tarjeta demo", "Transferencia simulada" };
        Assert.Equal(aceptadas, PaymentMethodNames.StoreOptions.Select(o => o.Value));
        Assert.All(PaymentMethodNames.StoreOptions, o =>
        {
            Assert.DoesNotContain("simulad", o.Label + o.Help, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("demo", o.Label + o.Help, StringComparison.OrdinalIgnoreCase);
        });
        Assert.True(PaymentMethodNames.IsStoreOption(" tarjeta demo "));
        Assert.False(PaymentMethodNames.IsStoreOption("Crédito"));
    }

    [Theory]
    [InlineData("Retiro en local", "Retiro en local")]
    [InlineData(" retiro en local ", "Retiro en local")]
    [InlineData("Envío a domicilio", "Envío a domicilio")]
    [InlineData("Entrega por vendedor", "Envío a domicilio")]
    [InlineData(null, "Envío a domicilio")]
    public void LaTiendaSoloAceptaEnvioORetiro(string? recibido, string guardado) =>
        Assert.Equal(guardado, DeliveryTypes.Normalize(recibido));

    [Fact]
    public void ElCheckoutNoMuestraTextosDeSimulacion()
    {
        var vista = Leer("Proyecto_Final", "Views", "Cart", "Checkout.cshtml");

        Assert.DoesNotContain("simulad", vista, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Tarjeta demo", vista, StringComparison.Ordinal);
        Assert.DoesNotContain("value=\"Envío a domicilio\" readonly", vista, StringComparison.Ordinal);
        Assert.Contains("Forma de pago", vista, StringComparison.Ordinal);
        Assert.Contains("PaymentMethodNames.StoreOptions", vista, StringComparison.Ordinal);
        Assert.Contains("DeliveryTypes.Store", vista, StringComparison.Ordinal);
    }

    [Fact]
    public void ElControladorExigeDireccionSoloParaEnvio()
    {
        var fuente = Leer("Proyecto_Final", "Controllers", "CartController.cs");

        Assert.Contains("DeliveryTypes.Normalize(model.TipoEntrega)", fuente, StringComparison.Ordinal);
        Assert.Contains("!retiro && string.IsNullOrWhiteSpace(model.Provincia)", fuente, StringComparison.Ordinal);
        Assert.Contains("!retiro && string.IsNullOrWhiteSpace(model.DireccionDetalle)", fuente, StringComparison.Ordinal);
        Assert.Contains("DeliveryTypes.StorePickupAddress", fuente, StringComparison.Ordinal);
        Assert.Contains("PaymentMethodNames.IsStoreOption(model.MetodoPago)", fuente, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Services", "EmailService.cs", "PaymentMethodNames.Display(checkout.MetodoPago)")]
    [InlineData("Services", "ClientAccountPdf.cs", "PaymentMethodNames.Display(f.MetodoPago)")]
    [InlineData("Views/ClientPortal", "Invoices.cshtml", "PaymentMethodNames.Display(factura.MetodoPago)")]
    [InlineData("Views/ClientPortal", "Statement.cshtml", "PaymentMethodNames.Display(factura.MetodoPago)")]
    [InlineData("Views/Clients", "Details.cshtml", "PaymentMethodNames.Display(factura.MetodoPago)")]
    [InlineData("Views/OrdersAdmin", "Detail.cshtml", "PaymentMethodNames.DisplayStatus(Model.EstadoPago, Model.MetodoPago)")]
    public void TodasLasSalidasUsanElNombreReal(string carpeta, string archivo, string uso) =>
        Assert.Contains(uso, Leer(new[] { "Proyecto_Final" }.Concat(carpeta.Split('/')).Append(archivo).ToArray()), StringComparison.Ordinal);

    [Fact]
    public void LaColumnaAccionesTieneUnSoloEstandarEnTodoElSistema()
    {
        var layout = Leer("Proyecto_Final", "Views", "Shared", "_Layout.cshtml");
        var js = Leer("Proyecto_Final", "wwwroot", "js", "tablas-acciones.js");
        var css = Leer("Proyecto_Final", "wwwroot", "css", "tablas-acciones.css");

        Assert.Contains("~/js/tablas-acciones.js", layout, StringComparison.Ordinal);
        Assert.True(layout.IndexOf("~/css/tablas-acciones.css", StringComparison.Ordinal)
            > layout.IndexOf("~/css/design-system-buttons.css", StringComparison.Ordinal), "tablas-acciones.css debe cargarse al final.");
        Assert.Contains("acci[oó]n(es)?", js, StringComparison.Ordinal);
        Assert.Contains("col-acciones", js, StringComparison.Ordinal);
        Assert.Contains("text-align: center !important", css, StringComparison.Ordinal);
        Assert.Contains("min-width: 0 !important", css, StringComparison.Ordinal);
        Assert.Contains("tabla-acciones-fija", js, StringComparison.Ordinal);
        Assert.Contains(".table.tabla-acciones-fija td.col-acciones", css, StringComparison.Ordinal);
        Assert.Contains("position: sticky", css, StringComparison.Ordinal);
    }

    private static string Leer(params string[] partes)
    {
        var directorio = new DirectoryInfo(AppContext.BaseDirectory);
        while (directorio != null && !File.Exists(Path.Combine(directorio.FullName, "Proyecto_Final.slnx")))
            directorio = directorio.Parent;
        var raiz = directorio?.FullName ?? throw new DirectoryNotFoundException("No se encontró la raíz del repositorio.");
        return File.ReadAllText(Path.Combine([raiz, .. partes]));
    }
}
