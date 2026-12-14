using static Research;
SQLitePCL.raw.SetProvider(new SQLitePCL.SQLite3Provider_sqlite3());
string dir=Directory.CreateTempSubdirectory().FullName;
using var db=new Store(Path.Combine(dir,"test.db"));
Reply Run(Request q,string role="Admin")=>db.Run(q,"Test",role);
void Check(bool ok){if(!ok)throw new Exception("Test fehlgeschlagen");}
void Reject(Action a){try{a();}catch{return;}throw new Exception("Aktion akzeptiert");}
var v=Run(new(-1)).Revision;
var demo=Demo(new DateTime(2026,12,14));
Reject(()=>Run(new(v,demo,"write"),"Lesen"));
Run(new(v,demo,"write"));
Reject(()=>Run(new(v,demo,"write")));
var s=Run(new(-1));var data=s.Data;var rows=Join(data).ToList();
Check(rows.Count==12&&rows[0].V("Alter")=="83"&&Age("15.12.1943","14.12.2026")=="82");
Check(rows.Count(x=>Fits(x,Children(data,x.Id),"Alter>=60;Device.Produkt:Demo;Status=Erledigt"))==1);
Check(!Fits(rows[0],Children(data,rows[0].Id),"Device.Produkt=Demo 2;Device.Anzahl=2"));
Reject(()=>Run(new(s.Revision,new(){new("Aufgabe",null,new()),new("Patient",data["Patient"][0],null)},"write")));
Check(Run(new(-1)).Data["Aufgabe"].Count==0);
Run(new(-1,null,"backup"));
using var copy=new Store(Directory.GetFiles(dir,"*.db",SearchOption.AllDirectories).Single(x=>x.Contains("Sicherungen")));
Check(copy.Run(new(-1),"Test","Admin").Data["Termin"].Count==12);
Console.WriteLine("OK: Relationen, Alter, Filter, Leserecht, Versionskonflikt, Rollback, Backup und Wiederöffnung");
