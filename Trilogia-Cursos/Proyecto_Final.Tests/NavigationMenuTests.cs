using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Proyecto_Final.Services;

namespace Proyecto_Final.Tests;

/// <summary>Menú web según permisos: cada perfil ve las pantallas que su autorización le deja abrir.</summary>
public sealed class NavigationMenuTests
{
    // Permisos por perfil en la base demo con 0200–0265 y la 0251 (código:módulo de dbo.Permisos).
    private static readonly Dictionary<string, string> Profiles = new()
    {
        ["Empleado"] = "CONSULTAS_ATENDER:Consultas,CONSULTAS_VER:Consultas,DASHBOARD_VER:Dashboard,FACTURACION_VER:Facturación,"
            + "INVENTARIO_MOVIMIENTOS:Inventario,INVENTARIO_VER:Inventario,MOVIL_ACCESO:Movil,PEDIDOS_CAMBIAR_ESTADO:Pedidos,PEDIDOS_VER:Pedidos,"
            + "RRHH_JORNADAS_REGISTRAR:RRHH,RRHH_JORNADAS_VER_PROPIAS:RRHH,VENTA_MOVIL_CREAR_PEDIDO:Venta móvil,VENTA_MOVIL_OFFLINE_SYNC:Venta móvil",
        ["Vendedor"] = "MOVIL_ACCESO:Movil,RRHH_JORNADAS_REGISTRAR:RRHH,RRHH_JORNADAS_VER_PROPIAS:RRHH,"
            + "VENTA_MOVIL_CREAR_PEDIDO:Venta móvil,VENTA_MOVIL_OFFLINE_SYNC:Venta móvil",
        ["Gerente"] = "ACTIVOS_GESTIONAR:Activos,ASISTENTE_METRICAS:Asistente,COMODATOS_CONSULTAR:Activos,CUARENTENA_GESTIONAR:Inventario,"
            + "DEVOLUCIONES_GESTIONAR:Inventario,ENTREGAS_EVIDENCIA_VER:Entregas,ENTREGAS_TABLERO_VER:Entregas,FINANZAS_INGRESOS_EGRESOS_VER:Finanzas,"
            + "FLOTA_MANTENIMIENTO:Flota,GASTOS_VER:Gastos,INVENTARIO_VER:Inventario,LIQUIDACION_FINANCIERA:Finanzas,METAS_GESTIONAR:Metas y KPIs,"
            + "MOVIL_ACCESO:Movil,PEDIDOS_AUTORIZAR_RECHAZAR:Pedidos,PEDIDOS_VER:Pedidos,PLANILLA_APROBAR:Planilla,PLANILLA_VER:Planilla,PRESUPUESTOS_APROBAR:Presupuestos,"
            + "PRESUPUESTOS_COMPARAR:Presupuestos,PRESUPUESTOS_VER:Presupuestos,PROMOCIONES_GESTIONAR:Promociones,"
            + "RECLAMOS_GESTIONAR:Servicio al cliente,REPORTE_KPI:Metas y KPIs,REPORTES_DASHBOARD:Reportes,REPORTES_VENDEDORES_VER:Reportes,"
            + "REPORTES_VENTAS_VER:Reportes,RRHH_JORNADAS_REGISTRAR:RRHH,RRHH_JORNADAS_VER_PROPIAS:RRHH,RUTAS_GESTIONAR:Rutas",
        ["Chofer"] = "ENTREGAS_ACTUALIZAR:Entregas,ENTREGAS_EVIDENCIA_REGISTRAR:Entregas,FLOTA_KILOMETRAJE:Flota,FLOTA_KILOMETRAJE_PROPIO:Flota,"
            + "MOVIL_ACCESO:Movil,RRHH_JORNADAS_REGISTRAR:RRHH,RRHH_JORNADAS_VER_PROPIAS:RRHH",
        ["Supervisor"] = "EMPLEADOS_CREAR:Empleados,EMPLEADOS_EDITAR:Empleados,EMPLEADOS_VER:Empleados,MOVIL_ACCESO:Movil,"
            + "PLANILLA_BOLETAS_GESTIONAR:Planilla,RRHH_JORNADAS_APROBAR:RRHH,RRHH_JORNADAS_REGISTRAR:RRHH,RRHH_JORNADAS_VER_PROPIAS:RRHH",
        ["Cajero"] = "FINANZAS_INGRESOS_EGRESOS_VER:Finanzas,LIQUIDACION_FINANCIERA:Finanzas,MOVIL_ACCESO:Movil,RRHH_JORNADAS_REGISTRAR:RRHH,RRHH_JORNADAS_VER_PROPIAS:RRHH",
        ["Bodeguero"] = "COMPRAS_ORDENES_RECIBIR:Compras,COMPRAS_ORDENES_VER:Compras,INVENTARIO_MOVIMIENTOS:Inventario,INVENTARIO_VER:Inventario,"
            + "MOVIL_ACCESO:Movil,PEDIDOS_PREPARAR:Pedidos,PEDIDOS_VER:Pedidos,RRHH_JORNADAS_REGISTRAR:RRHH,RRHH_JORNADAS_VER_PROPIAS:RRHH",
        ["Facturador"] = "FACTURACION_VER:Facturación,MOVIL_ACCESO:Movil,PEDIDOS_VER:Pedidos,RRHH_JORNADAS_REGISTRAR:RRHH,RRHH_JORNADAS_VER_PROPIAS:RRHH",
        ["Crédito y Cobro"] = "CLIENTES_VER:Clientes,CREDITOS_VER:Créditos,MOVIL_ACCESO:Movil,RRHH_JORNADAS_REGISTRAR:RRHH,RRHH_JORNADAS_VER_PROPIAS:RRHH",
        ["Compras"] = "COMPRAS_ORDENES_VER:Compras,COMPRAS_SUGERENCIAS_VER:Compras,INVENTARIO_VER:Inventario,MOVIL_ACCESO:Movil,"
            + "PROVEEDORES_VER:Compras,RRHH_JORNADAS_REGISTRAR:RRHH,RRHH_JORNADAS_VER_PROPIAS:RRHH",
        ["Soporte"] = "CONSULTAS_ATENDER:Consultas,CONSULTAS_VER:Consultas,MOVIL_ACCESO:Movil,RRHH_JORNADAS_REGISTRAR:RRHH,RRHH_JORNADAS_VER_PROPIAS:RRHH",
        ["Auditor Interno"] = "AUDITORIA_VER:Auditoría,COMODATOS_CONSULTAR:Activos,MOVIL_ACCESO:Movil,RRHH_JORNADAS_REGISTRAR:RRHH,RRHH_JORNADAS_VER_PROPIAS:RRHH",
        ["Cliente"] = "",
    };

    public static TheoryData<string, string> ExpectedPanels => new()
    {
        { "Empleado", "Inventario/Inventario|Inventario/Movimientos|Ventas y Pedidos/Pedidos|Ventas y Pedidos/Facturación|Reportes y Gerencia/Dashboard|Clientes/Consultas" },
        { "Vendedor", "" },
        { "Gerente", "Inventario/Inventario|Inventario/Movimientos|Inventario/Devoluciones|Inventario/Cuarentena|Inventario/Activos"
            + "|Ventas y Pedidos/Pedidos|Ventas y Pedidos/Pedidos retenidos|Ventas y Pedidos/Promociones"
            + "|Logística y Flota/Rutas y Entregas|Logística y Flota/Tablero de entregas|Logística y Flota/Vehículos|Logística y Flota/Mantenimiento"
            + "|Logística y Flota/Alertas de flota|Logística y Flota/Comodatos|Logística y Flota/Rentabilidad de comodatos"
            + "|Finanzas/Liquidación de cobros|Finanzas/Presupuestos anuales|Finanzas/Gastos operativos|Finanzas/Presupuesto vs. real|Finanzas/Ingresos y Egresos"
            + "|Reportes y Gerencia/Tablero gerencial|Reportes y Gerencia/Reporte de ventas|Reportes y Gerencia/Reporte de inventario|Reportes y Gerencia/Desempeño de vendedores"
            + "|Reportes y Gerencia/Metas de ventas|Reportes y Gerencia/Reporte de KPIs|Clientes/Reclamos|Personal/Planilla" },
        { "Chofer", "Logística y Flota/Kilometraje" },
        { "Supervisor", "Personal/Empleados|Personal/Solicitudes (licencias)|Personal/Aprobar jornadas|Personal/Boletas de pago" },
        { "Cajero", "Finanzas/Liquidación de cobros|Finanzas/Ingresos y Egresos" },
        { "Bodeguero", "Inventario/Inventario|Inventario/Movimientos|Ventas y Pedidos/Pedidos|Finanzas/Órdenes de compra" },
        { "Facturador", "Ventas y Pedidos/Pedidos|Ventas y Pedidos/Facturación" },
        { "Crédito y Cobro", "Ventas y Pedidos/Cuentas por Cobrar|Clientes/Clientes|Clientes/Créditos" },
        { "Compras", "Inventario/Inventario|Inventario/Movimientos|Finanzas/Proveedores|Finanzas/Órdenes de compra" },
        { "Soporte", "Clientes/Consultas" },
        { "Auditor Interno", "Logística y Flota/Rentabilidad de comodatos|Seguridad/Auditoría" },
        { "Cliente", "" },
    };

    [Theory]
    [MemberData(nameof(ExpectedPanels))]
    public async Task CadaPerfilVeSoloLasPantallasQuePuedeAbrir(string role, string expected)
    {
        var service = new NavigationMenuService(new FakePermissions(Profiles[role]));

        var panel = await service.GetAdminPanelAsync(role);

        var visible = panel.Where(s => !NavigationMenu.IsStaffSection(s)).SelectMany(s => s.Links.Select(l => $"{s.Label}/{l.Label}"));
        Assert.Equal(expected, string.Join("|", visible));
    }

    private const string Personal = "Mi espacio/Mi portal|Mi espacio/Mis jornadas|Mi espacio/Mis boletas";

    /// <summary>Lo que antes eran botones sueltos de la barra, ahora en «Mi espacio» y «Herramientas», por puesto.</summary>
    public static TheoryData<string, string> ExpectedStaffSections => new()
    {
        { "Empleado", Personal + "|Herramientas/Venta móvil|Herramientas/Asistente|Herramientas/Aplicación móvil" },
        { "Vendedor", Personal + "|Mi espacio/Mi meta|Herramientas/Venta móvil|Herramientas/Asistente|Herramientas/Aplicación móvil" },
        { "Gerente", Personal + "|Herramientas/Asistente|Herramientas/Aplicación móvil" },
        { "Chofer", Personal + "|Mi espacio/Mis entregas|Herramientas/Asistente|Herramientas/Aplicación móvil" },
        { "Bodeguero", Personal + "|Herramientas/Asistente|Herramientas/Aplicación móvil" },
        { "Supervisor", Personal + "|Herramientas/Aplicación móvil" },
        { "Cajero", Personal + "|Herramientas/Aplicación móvil" },
        { "Facturador", Personal + "|Herramientas/Aplicación móvil" },
        { "Crédito y Cobro", Personal + "|Herramientas/Aplicación móvil" },
        { "Compras", Personal + "|Herramientas/Aplicación móvil" },
        { "Soporte", Personal + "|Herramientas/Aplicación móvil" },
        { "Auditor Interno", Personal + "|Herramientas/Aplicación móvil" },
        { "Cliente", "" },
    };

    [Theory]
    [MemberData(nameof(ExpectedStaffSections))]
    public async Task LoPersonalYLasHerramientasLasVeCadaPuestoSegunSuPantalla(string role, string expected)
    {
        var service = new NavigationMenuService(new FakePermissions(Profiles[role]));

        var panel = await service.GetAdminPanelAsync(role);

        var visible = panel.Where(NavigationMenu.IsStaffSection).SelectMany(s => s.Links.Select(l => $"{s.Label}/{l.Label}"));
        Assert.Equal(expected, string.Join("|", visible));
    }

    [Theory]
    [InlineData("Administrador", true)]
    [InlineData("Gerente", true)]
    [InlineData("Empleado", false)]
    [InlineData("Bodeguero", false)]
    [InlineData("Compras", false)]
    public async Task ElBotonReporteDeInventarioSoloLoVenQuienPuedeAbrirlo(string role, bool expected)
    {
        var permissions = role == "Administrador" ? "" : Profiles[role];
        var service = new NavigationMenuService(new FakePermissions(permissions));

        Assert.Equal(expected, await service.CanOpenAsync(role, "InventoryReport", "Index"));
    }

    [Fact]
    public async Task ElAdministradorConservaTodoElPanel()
    {
        var service = new NavigationMenuService(new FakePermissions(""));

        var panel = await service.GetAdminPanelAsync("Administrador");

        Assert.Equal(NavigationMenu.AdminPanel.Select(s => s.Label), panel.Select(s => s.Label));
        // Todo menos «Mi meta», que es una pantalla exclusiva del Vendedor.
        var missing = NavigationMenu.AdminPanel.SelectMany(s => s.Links).Except(panel.SelectMany(s => s.Links));
        Assert.Equal(["MyGoal/Index"], missing.Select(l => $"{l.Controller}/{l.Action}"));
        Assert.Equal(58, panel.Sum(s => s.Links.Count));
    }

    [Fact]
    public async Task SinPermisoNoAparecenLosBotonesQueLlevabanAAccesoDenegado()
    {
        var supervisor = await new NavigationMenuService(new FakePermissions(Profiles["Supervisor"])).GetAdminPanelAsync("Supervisor");
        var compras = await new NavigationMenuService(new FakePermissions(Profiles["Compras"])).GetAdminPanelAsync("Compras");

        Assert.DoesNotContain(supervisor.SelectMany(s => s.Links), l => l.Controller == "Payroll");
        Assert.DoesNotContain(compras.SelectMany(s => s.Links), l => l.Controller == "PriceHistory");
    }

    [Theory]
    [InlineData("Kpis", "Report", "METAS_GESTIONAR", "REPORTE_KPI")]
    [InlineData("Returns", "Quarantine", "DEVOLUCIONES_GESTIONAR", "CUARENTENA_GESTIONAR")]
    [InlineData("Employees", "Index", "", "EMPLEADOS_VER")]
    public void LaExigenciaSeLeeDelControladorYDeLaAccion(string controller, string action, string classCode, string actionCode)
    {
        var access = NavigationMenu.GetScreenAccess(controller, action);

        Assert.Equal(new[] { classCode, actionCode }, access.Permissions.Select(p => p.Code));
    }

    [Fact]
    public async Task UnaPantallaConRolesFijosNoSeMuestraAOtroRol()
    {
        var service = new NavigationMenuService(new FakePermissions(Profiles["Gerente"]));

        // G2-36: Mi portal ya no tiene roles fijos (se abre a todo el personal con expediente).
        Assert.True(await service.CanOpenAsync("Gerente", "EmployeePortal", "Index"));
        Assert.True(await service.CanOpenAsync("Vendedor", "EmployeePortal", "Index"));
        // Mis jornadas depende del permiso de ver las jornadas propias, no del nombre del rol.
        Assert.True(await service.CanOpenAsync("Gerente", "MyAttendance", "Index"));
        Assert.False(await new NavigationMenuService(new FakePermissions(Profiles["Cliente"])).CanOpenAsync("Cliente", "MyAttendance", "Index"));
        Assert.False(await service.CanOpenAsync(null, "Inventory", "Index"));
    }

    [Fact]
    public void TodasLasOpcionesDelPanelLlevanAUnaPantallaProtegidaExistente()
    {
        foreach (var section in NavigationMenu.AdminPanel)
        {
            foreach (var link in section.Links)
            {
                var access = NavigationMenu.GetScreenAccess(link.Controller, link.Action);
                // «Mi espacio» y «Herramientas» son del personal: piden sesión o un rol, no un permiso administrativo.
                Assert.True(access.Permissions.Count > 0 || (NavigationMenu.IsStaffSection(section) && RequiresSession(link.Controller)),
                    $"{link.Controller}.{link.Action} no exige permiso administrativo.");
            }
        }
    }

    [Fact]
    public void LosAccesosDirectosDelLayoutConsultanLaMismaPantallaQueAbren()
    {
        var layout = MobileCorreccionesTests.Read("Proyecto_Final", "Views", "Shared", "_Layout.cshtml");
        var checks = Regex.Matches(layout,
            @"MenuAccess\.CanOpenAsync\(userRole, ""(\w+)"", ""(\w+)""\)\)\s*\{\s*<a asp-controller=""(\w+)"" asp-action=""(\w+)""");

        Assert.Equal(Regex.Matches(layout, @"MenuAccess\.CanOpenAsync\(").Count, checks.Count);
        foreach (Match check in checks)
        {
            Assert.Equal(check.Groups[1].Value, check.Groups[3].Value);
            Assert.Equal(check.Groups[2].Value, check.Groups[4].Value);
            NavigationMenu.GetScreenAccess(check.Groups[1].Value, check.Groups[2].Value);
        }

        // El panel ya no depende del rol Administrador ni de menús fijos por puesto.
        Assert.DoesNotContain("financeMenu", layout, StringComparison.Ordinal);
        Assert.DoesNotContain("isPurchasing", layout, StringComparison.Ordinal);
        Assert.DoesNotContain("isSupervisor", layout, StringComparison.Ordinal);
    }

    [Fact]
    public void LaBarraPrincipalSoloTieneLoGeneralYLoDemasVaEnElPanel()
    {
        var layout = MobileCorreccionesTests.Read("Proyecto_Final", "Views", "Shared", "_Layout.cshtml");
        var panel = NavigationMenu.AdminPanel.SelectMany(s => s.Links).Select(l => $"{l.Controller}/{l.Action}").ToHashSet();

        // Los accesos sueltos (con fondo vino) salieron de la barra y quedaron dentro de «Administración».
        Assert.DoesNotContain("nav-highlight", layout, StringComparison.Ordinal);
        foreach (var screen in new[] { "EmployeePortal/Index", "MyAttendance/Index", "MyPaySlips/Index", "MyGoal/Index", "DriverDeliveries/Index",
                     "SellerOrders/Index", "Assistant/Index", "MobileApp/Index", "ManagerOrders/Index" })
        {
            var controller = screen.Split('/')[0];
            Assert.DoesNotContain($"asp-controller=\"{controller}\"", layout, StringComparison.Ordinal);
            Assert.Contains(screen, panel);
        }

        // Todos los botones de la barra comparten el mismo estilo; los desplegables llevan su flecha.
        var bar = layout[layout.IndexOf("main-nav-2027", StringComparison.Ordinal)..];
        bar = bar[..bar.IndexOf("</nav>", StringComparison.Ordinal)];
        var navLinks = Regex.Matches(bar, @"class=""[^""]*nav-link[^""]*""|class=""@NavClass\(");
        Assert.True(navLinks.Count >= 7);
        Assert.All(navLinks.Cast<Match>().Where(m => m.Value.Contains("nav-link")), m => Assert.Contains("nav-btn", m.Value, StringComparison.Ordinal));
        Assert.Equal(Regex.Matches(bar, @"nav-btn--menu dropdown-toggle").Count, Regex.Matches(bar, @"nav-btn__caret").Count);
    }

    [Fact]
    public void ElEncabezadoEsUnaSolaFranjaYLasCategoriasSeFiltranDesdeLaTienda()
    {
        var layout = MobileCorreccionesTests.Read("Proyecto_Final", "Views", "Shared", "_Layout.cshtml");
        var tienda = MobileCorreccionesTests.Read("Proyecto_Final", "wwwroot", "css", "sprint3-storefront-polish.css");

        // Ya no hay franja superior aparte ni botón «Categorías» junto al logo.
        Assert.DoesNotContain("class=\"container-fluid topbar\"", layout, StringComparison.Ordinal);
        Assert.DoesNotContain("header-categories-button", layout, StringComparison.Ordinal);
        Assert.Equal(1, Regex.Matches(layout, @"modern-nav-shell site-header\b").Count);

        // Datos de la empresa junto al logo; avisos fuera del recuadro de la cuenta, que conserva el cierre de sesión.
        var header = layout[layout.IndexOf("site-header__identity", StringComparison.Ordinal)..layout.IndexOf("<main role=\"main\">", StringComparison.Ordinal)];
        Assert.Contains("San José, Costa Rica", header, StringComparison.Ordinal);
        var bell = header.IndexOf("asp-controller=\"Notifications\"", StringComparison.Ordinal);
        var panel = header.IndexOf("<div class=\"user-panel\">", StringComparison.Ordinal);
        Assert.True(bell > 0 && panel > bell);
        Assert.Contains("asp-action=\"Logout\"", header[panel..], StringComparison.Ordinal);

        // La lista de categorías de la Tienda se desplaza por dentro si no cabe en la pantalla.
        Assert.Matches(@"\.s3-shop-filter-list \{[^}]*overflow-y: auto", tienda);
        Assert.Matches(@"\.s3-shop-sidebar \{[^}]*max-height: calc\(100vh", tienda);
    }

    [Fact]
    public async Task ElClienteNoTienePanelAunqueAlgunasPantallasSoloPidanSesion()
    {
        var service = new NavigationMenuService(new FakePermissions(""));

        Assert.Empty(await service.GetAdminPanelAsync("Cliente"));
        Assert.Empty(await service.GetAdminPanelAsync(null));
    }

    private static bool RequiresSession(string controller) =>
        typeof(NavigationMenu).Assembly.GetTypes()
            .Single(t => t.Name == controller + "Controller")
            .GetCustomAttributes(true)
            .Any(a => a is Proyecto_Final.Filters.SessionAuthorizeAttribute or Proyecto_Final.Filters.AdminAuthorizeAttribute);

    /// <summary>Imita AdminDbService: código exacto, o módulo por nombre del módulo o prefijo del código.</summary>
    private sealed class FakePermissions(string granted) : IRolePermissionService
    {
        private readonly List<(string Code, string Module)> _granted = granted
            .Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(p => p.Split(':'))
            .Select(p => (p[0], p[1]))
            .ToList();

        public Task<bool> HasCodePermissionAsync(string roleName, string permissionCode) =>
            Task.FromResult(_granted.Any(g => g.Code == permissionCode));

        public Task<bool> HasModulePermissionAsync(string? roleName, string module)
        {
            var key = Normalize(module);
            var aliases = key is "admin" or "dashboard" ? new[] { "admin", "dashboard" } : new[] { key };
            var prefixes = key switch
            {
                "admin" or "dashboard" => new[] { "DASHBOARD_" },
                "seguridad" => new[] { "ROLES_", "PERMISOS_" },
                "facturacion" or "auditoria" or "creditos" or "clientes" or "consultas" or "inventario" or "pedidos"
                    => new[] { key.ToUpperInvariant() + "_" },
                _ => Array.Empty<string>(),
            };
            return Task.FromResult(_granted.Any(g =>
                aliases.Contains(Normalize(g.Module)) || prefixes.Any(p => g.Code.StartsWith(p, StringComparison.Ordinal))));
        }

        private static string Normalize(string value) =>
            new string(value.Normalize(NormalizationForm.FormD)
                .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                .ToArray()).Trim().ToLowerInvariant();
    }
}
