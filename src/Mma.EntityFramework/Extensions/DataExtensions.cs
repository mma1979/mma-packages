namespace Mma.EntityFramework.Extensions
{
    public static class DataExtensions
    {
        public static bool ExecuteStoredProcedure(this DbContext context, string query, object? parameter = null)
        {
            var connection = (SqlConnection)context.Database.GetDbConnection();
            var shouldClose = connection.State != ConnectionState.Open;

            using var command = new SqlCommand(query, connection)
            {
                CommandType = CommandType.StoredProcedure
            };

            if (parameter is not null)
            {
                var parameters = parameter.GetType().GetProperties()
                    .Select(p => new SqlParameter($"@{p.Name}", p.GetValue(parameter) ?? DBNull.Value))
                    .ToArray();
                command.Parameters.AddRange(parameters);
            }

            if (shouldClose)
                connection.Open();

            try
            {
                var effected = command.ExecuteNonQuery();
                return effected > 0;
            }
            finally
            {
                if (shouldClose && connection.State == ConnectionState.Open)
                    connection.Close();
            }
        }
    }
}
