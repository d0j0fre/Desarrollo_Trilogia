using Microsoft.Data.SqlClient;

namespace Proyecto_Final.Services
{
    // Decide si una falla de base de datos es pasajera (la base de Azure despertando, un corte de red,
    // un tiempo agotado o un límite de recursos) para responder 503 en vez de 500.
    // No se usa SqlException.IsTransient porque en Microsoft.Data.SqlClient 5.2.2 no está implementado:
    // se hereda de DbException y siempre devuelve false.
    public static class TransientDatabaseFailures
    {
        private static readonly HashSet<int> NumerosTemporales = new()
        {
            -2,     // Tiempo de espera agotado.
            53,     // No se encontró el servidor o no está accesible.
            121,    // Semáforo agotado en la red.
            233,    // La conexión se cerró al iniciar sesión.
            4060,   // La base de datos no está disponible todavía.
            10053,  // El equipo remoto cerró la conexión.
            10054,  // La conexión se restableció.
            10060,  // La conexión no respondió a tiempo.
            10928,  // Límite de recursos de Azure SQL.
            10929,  // Límite de recursos de Azure SQL.
            40143,  // El servicio no pudo procesar la solicitud.
            40197,  // El servicio tuvo un error al procesar la solicitud.
            40501,  // El servicio está ocupado.
            40613,  // La base de datos no está disponible (base dormida en Azure).
            42108,  // No se pudo conectar al servidor.
            42109,  // El grupo elástico está ocupado.
            49918,  // Recursos insuficientes.
            49919,  // Demasiadas operaciones en curso.
            49920,  // Demasiadas operaciones en curso.
        };

        public static bool IsTransient(Exception? exception)
        {
            for (var actual = exception; actual is not null; actual = actual.InnerException)
            {
                switch (actual)
                {
                    case SqlException sql when sql.Errors.Cast<SqlError>().Any(error => NumerosTemporales.Contains(error.Number)):
                    case TimeoutException:
                        return true;
                    case AggregateException aggregate when aggregate.InnerExceptions.Any(IsTransient):
                        return true;
                }
            }

            return false;
        }
    }
}
