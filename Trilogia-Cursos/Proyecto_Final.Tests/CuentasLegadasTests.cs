namespace Proyecto_Final.Tests;

/// <summary>
/// Cuentas presupuestarias legadas (Gastos > /Expenses/Accounts): consulta de solo lectura del modelo mensual
/// anterior. Su procedimiento solo existe en los scripts de database_Esteban, que no se instalan en la base oficial,
/// así que la pantalla debe mostrar "No hay cuentas legadas" en vez de fallar con error 500.
/// </summary>
public sealed class CuentasLegadasTests
{
    [Fact]
    public void ListaDeCuentasLegadasRevisaQueExistaElProcedimientoAntesDeLlamarlo()
    {
        var fuente = File.ReadAllText(SourcePath("Proyecto_Final", "Services", "ExpensesDbService.cs"));
        var metodo = fuente[fuente.IndexOf("GetAccountsAsync()", StringComparison.Ordinal)..];
        metodo = metodo[..metodo.IndexOf("UpsertAccountAsync", StringComparison.Ordinal)];

        var revision = metodo.IndexOf("OBJECT_ID(N'dbo.sp_CuentasPresupuestarias_List', N'P')", StringComparison.Ordinal);
        var llamada = metodo.IndexOf("new SqlCommand(\"dbo.sp_CuentasPresupuestarias_List\"", StringComparison.Ordinal);
        Assert.True(revision >= 0, "Falta revisar que exista el procedimiento.");
        Assert.True(llamada > revision, "La revisión debe ir antes de llamar al procedimiento.");
        Assert.Contains("return lista;", metodo[revision..llamada], StringComparison.Ordinal);
    }

    [Fact]
    public void LaPantallaMuestraUnMensajeCuandoNoHayCuentasLegadas()
    {
        var vista = File.ReadAllText(SourcePath("Proyecto_Final", "Views", "Expenses", "Accounts.cshtml"));

        Assert.Contains("No hay cuentas legadas.", vista, StringComparison.Ordinal);
        Assert.Contains("asp-controller=\"Budgets\"", vista, StringComparison.Ordinal);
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
