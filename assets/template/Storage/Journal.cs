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
        cmd.CommandText="CREATE TABLE IF NOT EXISTS events(id INTEGER PRIMARY KEY, at TEXT, msg TEXT, target REAL); CREATE TABLE IF NOT EXISTS alarms(id INTEGER PRIMARY KEY, raised TEXT, code TEXT, ack TEXT, cleared TEXT, reason TEXT); UPDATE alarms SET cleared=datetime('now'),reason='会话结束，恢复未知' WHERE cleared IS NULL";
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
    // 报警确认和恢复是两个独立事件。
    public void Alarm(string code,bool active,bool ack)
    {
        using var cmd=db.CreateCommand();
        cmd.CommandText=!active?
            "UPDATE alarms SET cleared=datetime('now'),reason='恢复' WHERE code=$code AND cleared IS NULL":
            ack?"UPDATE alarms SET ack=datetime('now') WHERE code=$code AND cleared IS NULL AND ack IS NULL":
            "INSERT INTO alarms(raised,code) SELECT datetime('now'),$code WHERE NOT EXISTS(SELECT 1 FROM alarms WHERE code=$code AND cleared IS NULL)";
        cmd.Parameters.AddWithValue("$code",code);
        cmd.ExecuteNonQuery();
    }
    public int Completed()
    {
        using var cmd=db.CreateCommand();
        cmd.CommandText="SELECT count(*) FROM alarms WHERE ack IS NOT NULL AND reason='恢复'";
        return Convert.ToInt32(cmd.ExecuteScalar());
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