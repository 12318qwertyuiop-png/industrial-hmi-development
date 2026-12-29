using PlantApp;
using System.Text.Json;
static class ReplayTest
{
    public static async Task Run(string path,Action<bool,string> test)
    {
        var station=JsonSerializer.Deserialize<PointMap>(File.ReadAllText(path))!.Stations.Single();
        byte[] Frame(params byte[] data){
            ushort crc=Readback.Crc(data);
            return [..data,(byte)crc,(byte)(crc>>8)];
        }
        var words=Frame(7,3,4,1,104,0,8);
        var bit=Frame(7,1,1,1);
        var acq=new Acquisition();
        var scan=await acq.Once(new Replay(new([words,bit])),station,2000,default);
        test(scan.Source=="Replay" && scan.Values["Pressure"]==.36 && scan.Values["Running"]==1,"replay scale and bit");
        bit[3]=0;
        try{await acq.Once(new Replay(new([words,bit])),station,2000,default); throw new Exception("bad frame accepted");}
        catch(InvalidDataException){test(acq.Latest==null && acq.Success==1 && acq.Failed==1,"discard partial scan");}
    }
}