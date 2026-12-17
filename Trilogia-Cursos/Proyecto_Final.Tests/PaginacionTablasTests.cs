using System.Text.RegularExpressions;

namespace Proyecto_Final.Tests;

/// <summary>
/// Listados largos: 20 registros por página con paginador debajo (wwwroot/js/paginacion-tablas.js).
/// La paginación es de la pantalla: no cambia consultas, totales ni exportaciones.
/// </summary>
public sealed class PaginacionTablasTests
{
    // Listados e historiales que deben paginarse. Una pantalla nueva con historial se agrega aquí.
    public static TheoryData<string> ListadosPaginados => new()
    {
        "OrdersAdmin/Index", "SellerOrders/MyOrders", "ManagerOrders/Index", "Billing/Index",
        "ClientPortal/Index", "ClientPortal/Invoices", "ClientPortal/Warranties", "Clients/Index",
        "Credits/Index", "AccountsReceivableAdmin/Index", "RoutesAdmin/Index", "Finance/Index",
        "Finance/Merchandise", "Inventory/Index", "Inventory/Movements", "PurchaseOrders/Index",
        "Suppliers/Index", "PriceHistory/Index", "Returns/Index", "Returns/Quarantine", "Reclamos/Index",
        "WarrantyRequestsAdmin/Index", "Consultations/Index", "Promotions/Index", "Promotions/Segments",
        "Combos/Index", "Comodatos/Index", "Assets/Index", "Vehicles/Index", "Fleet/Alerts",
        "Fleet/Maintenance", "Fleet/Mileage", "Employees/Index", "Employees/LeaveRequests",
        "EmployeePortal/Index", "Attendance/Index", "MyAttendance/Index", "Payroll/Index",
        "PaySlips/Index", "MyPaySlips/Index", "Expenses/Accounts", "Audit/Index", "Roles/Index",
        "Permissions/Index",
    };

    [Theory]
    [MemberData(nameof(ListadosPaginados))]
    public void CadaListadoMarcaSusTablasParaPaginar(string vista)
    {
        var fuente = File.ReadAllText(SourcePath("Proyecto_Final", "Views", vista + ".cshtml"));

        var tablas = Regex.Matches(fuente, @"<table\b[^>]*>");
        Assert.NotEmpty(tablas);
        Assert.All(tablas, tabla => Assert.Contains("data-paginar", tabla.Value, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("Documents/Index")]
    [InlineData("Documents/Alerts")]
    [InlineData("Budgets/Index")]
    [InlineData("Expenses/Index")]
    public void LasPantallasQueYaPaginanEnElServidorNoSeVuelvenAPaginar(string vista)
    {
        // Ya piden una sola página a la base: paginar otra vez dentro de esa página confundiría.
        var fuente = File.ReadAllText(SourcePath("Proyecto_Final", "Views", vista + ".cshtml"));
        Assert.DoesNotContain("data-paginar", fuente, StringComparison.Ordinal);
    }

    [Fact]
    public void ElLayoutCargaElPaginadorEnTodasLasPaginas()
    {
        var layout = File.ReadAllText(SourcePath("Proyecto_Final", "Views", "Shared", "_Layout.cshtml"));

        Assert.Contains("~/js/paginacion-tablas.js", layout, StringComparison.Ordinal);
        Assert.Contains("~/css/paginacion-tablas.css", layout, StringComparison.Ordinal);
        Assert.True(File.Exists(SourcePath("Proyecto_Final", "wwwroot", "js", "paginacion-tablas.js")));
        Assert.True(File.Exists(SourcePath("Proyecto_Final", "wwwroot", "css", "paginacion-tablas.css")));
    }

    [Fact]
    public void ElPaginadorMuestraVeinteYRespetaBuscadoresFilasDeDetalleEImpresion()
    {
        var script = File.ReadAllText(SourcePath("Proyecto_Final", "wwwroot", "js", "paginacion-tablas.js"));
        var estilos = File.ReadAllText(SourcePath("Proyecto_Final", "wwwroot", "css", "paginacion-tablas.css"));

        Assert.Contains("PREDETERMINADO = 20", script, StringComparison.Ordinal);
        // Lo que oculta un buscador no se cuenta como página.
        Assert.Contains("style.display === 'none'", script, StringComparison.Ordinal);
        Assert.Contains("d-none", script, StringComparison.Ordinal);
        // Las filas desplegables (anular, completar, retirar) viajan con su fila.
        Assert.Contains("classList.contains('collapse')", script, StringComparison.Ordinal);
        Assert.Contains("MutationObserver", script, StringComparison.Ordinal);
        Assert.Contains("aria-current", script, StringComparison.Ordinal);
        // Al imprimir sale el listado completo y sin botones.
        Assert.Matches(new Regex(@"@media print\s*\{[^}]*\.tabla-pag-oculta\s*\{\s*display:\s*table-row"), estilos);
    }

    private static string SourcePath(params string[] parts)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "Proyecto_Final.slnx")))
            directory = directory.Parent;
        var root = directory?.FullName ?? throw new DirectoryNotFoundException("No se encontró la raíz del repositorio.");
        return Path.Combine([root, .. parts]);
    }
}
