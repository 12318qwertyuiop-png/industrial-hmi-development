using System.Net;
using PlantApp;
static class PreviewTest
{
    public static async Task Run(Action<bool,string> test)
    {
        SQLitePCL.raw.SetProvider(new SQLitePCL.SQLite3Provider_winsqlite3());
        using var db=new Journal(":memory:");
        using var session=new Session(new Config("预览","Pump",["泵"],.3,.6),db);
        await session.Share(IPAddress.Loopback);
        var uri=new Uri(session.Link!);
        using var client=new HttpClient{BaseAddress=uri,Timeout=TimeSpan.FromSeconds(5)};
        test((await client.GetAsync("/snapshot")).StatusCode==HttpStatusCode.Unauthorized,"anonymous blocked");
        client.DefaultRequestHeaders.Authorization=new("Bearer",uri.Fragment[1..]);
        test((await client.GetStringAsync("/")).Contains("rotateY") && session.Qr().Length>100,"overview and QR");
        session.Advance();
        test((await client.GetStringAsync("/snapshot")).Contains("Target"),"viewer read");
        test((await client.PostAsync("/snapshot",null)).StatusCode==HttpStatusCode.MethodNotAllowed,"viewer cannot post");
        await Task.Delay(3600);
        test((await client.GetAsync("/snapshot")).StatusCode==HttpStatusCode.ServiceUnavailable,"expired hidden");
    }
}