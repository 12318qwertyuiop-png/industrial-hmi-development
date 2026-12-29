using PlantApp;
using System.Text.Json;
var c=JsonSerializer.Deserialize<Config>(File.ReadAllText(args[0]))!;
var s=new Simulator(c);
void Test(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS "+name);}
Test(!s.Running.Any(x=>x),"initial stop");
s.All(true); s.Tick(); Test(s.Value>0,"process response");
s.Fault();s.Confirm();s.All(true);Test(s.Ack&&!s.Running.Any(x=>x),"ack does not unlock");
s.Fault();Test(!s.Alarm&&!s.Running.Any(x=>x),"no auto restart");
var h=new Heartbeat(3000);h.Observe(true,65535,0);Test(!h.Valid(1),"cache");
h.Observe(true,0,1);Test(h.Valid(2)&&!h.Valid(3001),"wrap and expiry");
h.Reset();h.Observe(true,1,4000);Test(!h.Valid(4000),"reconnect");
var t=new StepTrace(new Dictionary<string,string[]>{{"A",["B"]},{"B",["C"]},{"C",[]}});
t.Observe("A");t.Observe("B");Test(t.Previous=="A","adjacent");
t.Observe("A");Test(t.Previous==null,"skip");
Test(Readback.Crc("123456789"u8)==0x4B37,"CRC reference");
byte[] b=[1,3,2,128,0,0,0];
var crc=Readback.Crc(b.AsSpan(0,5));b[5]=(byte)crc;b[6]=(byte)(crc>>8);
Test(Readback.Decode(b,1,3,1,true)[0]==-32768,"signed word");
void Reject(int id){try{Readback.Decode(b,id,3,1);throw new Exception();}catch(InvalidDataException){Test(true,"reject "+id);}}
Reject(2); b[3]++;Reject(1);
await NetworkTest.Run(Test);
await PreviewTest.Run(Test);
await ReplayTest.Run("tests/replay-map.json",Test);
