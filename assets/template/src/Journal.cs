using Microsoft.Data.Sqlite;
namespace PlantApp;

// 每个工程独立数据库，只保存仿真参数和事件，不自动恢复启动状态。
public sealed class Journal : IDisposable
{
    readonly SqliteConnection db;
    public Journal(string file)
    {
        db=new(new SqliteConnectionStringBuilder {DataSource=file,Pooling=false}.ToString());
        db.Open();
        using var cmd=db.CreateCommand();
        cmd.CommandText="CREATE TABLE IF NOT EXISTS events(id INTEGER PRIMARY KEY, at TEXT, msg TEXT, target REAL)";
        cmd.ExecuteNonQuery();
    }
    public void Add(string text,double target)
    {
        using var cmd=db.CreateCommand();
        cmd.CommandText="INSERT INTO events(at,msg,target) VALUES($at,$msg,$v)";
        cmd.Parameters.AddWithValue("$at",DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        cmd.Parameters.AddWithValue("$msg",text);
        cmd.Parameters.AddWithValue("$v",target);
        cmd.ExecuteNonQuery();
    }
    public double? Last()
    {
        using var cmd=db.CreateCommand();
        cmd.CommandText="SELECT target FROM events ORDER BY id DESC LIMIT 1";
        return cmd.ExecuteScalar() as double?;
    }
    public string[] Recent()
    {
        using var cmd=db.CreateCommand();
        cmd.CommandText="SELECT at,msg FROM events ORDER BY id DESC LIMIT 100";
        using var rows=cmd.ExecuteReader();
        var result=new List<string>();
        while(rows.Read()) result.Add(rows.GetString(0)+"    "+rows.GetString(1));
        return result.ToArray();
    }
    public void Dispose()=>db.Dispose();
}