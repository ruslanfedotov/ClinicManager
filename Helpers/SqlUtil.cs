using System.Data;
using System.Data.Common;

namespace ClinicManager.Helpers;

/// <summary>Небольшие помощники для прямых SQL-запросов (используются вкладкой «Расписание»).</summary>
public static class SqlUtil
{
    public static void AddParam(DbCommand cmd, string name, object value)
    {
        var p = cmd.CreateParameter();
        p.ParameterName = name;
        if (value is DateTime) p.DbType = DbType.DateTime2;
        p.Value = value ?? DBNull.Value;
        cmd.Parameters.Add(p);
    }
}
