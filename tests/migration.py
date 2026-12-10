#!/usr/bin/env python3
"""Проверка настоящего запуска с базой v1, повторного запуска и отката ошибки FK."""
import argparse,json,os,pathlib,sqlite3,subprocess,tempfile,time,urllib.request
p=argparse.ArgumentParser();p.add_argument('--dotnet',default='dotnet');p.add_argument('--dll',required=True);a=p.parse_args()
root=pathlib.Path(__file__).resolve().parents[1];dll=str(pathlib.Path(a.dll).resolve());results=[]
def check(name,condition):
 assert condition,name
 results.append(name);print('PASS',name)
def fixture(path,broken=False):
 with sqlite3.connect(path) as c:
  c.executescript((root/'tests/fixtures/schema-v1.sql').read_text())
  c.executescript("""INSERT INTO Users VALUES(1,'Старый кондитер','old-admin@example.com','+79001112233','old-hash','Admin');
INSERT INTO Users VALUES(2,'Старый клиент','anna@example.com','+79002223344','client-hash','Customer');
INSERT INTO Products VALUES(1,'Старый торт','Описание','Состав','Торты',1800,'кг',1000,3,'/images/raspberry.png',1);
INSERT INTO Fillings VALUES(1,'Малина',0,1);
INSERT INTO Orders VALUES(42,2,1,'Название на момент заказа','/images/raspberry.png','Малина',2000,'кг',1750,3500,'Привет','Пожелание','Получатель','old@example.com','+79003334455','2027-01-10','14:00–16:00','Подтверждён','Внутренняя заметка','2026-12-01T10:00:00.0000000+00:00','old-key');""")
  if broken:c.execute('UPDATE Orders SET UserId=999 WHERE Id=42')
def boot(folder,port,should_work=True):
 env=dict(os.environ,SLOY_DATA_DIR=str(folder),ASPNETCORE_ENVIRONMENT='Production',ASPNETCORE_URLS=f'http://127.0.0.1:{port}')
 with (folder/'server.log').open('w') as log:
  proc=subprocess.Popen([a.dotnet,dll,'--contentRoot',str(root)],env=env,stdout=log,stderr=subprocess.STDOUT)
  try:
   ready=False
   for _ in range(150):
    if proc.poll() is not None:break
    try:
     with urllib.request.urlopen(f'http://127.0.0.1:{port}/health',timeout=.3) as r:ready=r.status==200
     if ready:break
    except Exception:time.sleep(.1)
   if should_work:check('Сервер запускается после миграции',ready)
   else:check('Повреждённая связь блокирует запуск',not ready and proc.poll() is not None)
  finally:
   if proc.poll() is None:proc.terminate();proc.wait(timeout=10)
with tempfile.TemporaryDirectory(prefix='sloy-migration-') as tmp:
 folder=pathlib.Path(tmp);path=folder/'sloy.db';fixture(path);boot(folder,5185)
 with sqlite3.connect(path) as c:
  check('После миграции 13 таблиц',c.execute("SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%'").fetchone()[0]==13)
  check('Пользователь и хеш сохранены',c.execute('SELECT Name,PasswordHash FROM Users WHERE Id=2').fetchone()==('Старый клиент','client-hash'))
  check('Роль перенесена',c.execute('SELECT RoleId FROM UserRoles WHERE UserId=1').fetchone()[0]==2)
  check('Заказ и сумма сохранены',c.execute('SELECT Total,AdminNote,RequestKey FROM Orders WHERE Id=42').fetchone()==(3500,'Внутренняя заметка','old-key'))
  check('Снимок позиции сохранён',c.execute('SELECT ProductName,UnitPrice,Image FROM OrderItems WHERE OrderId=42').fetchone()==('Название на момент заказа',1750,'/images/raspberry.png'))
  check('Импорт статуса отмечен',c.execute("SELECT Reason FROM OrderStatusHistory WHERE OrderId=42").fetchone()[0].startswith('Импорт'))
  check('Внешние ключи после переноса целы',c.execute('PRAGMA foreign_key_check').fetchall()==[])
  before=c.execute('SELECT COUNT(*) FROM OrderStatusHistory').fetchone()[0]
 check('Автоматическая резервная копия создана',len(list(folder.glob('*.before-v2-*.bak')))==1)
 boot(folder,5185)
 with sqlite3.connect(path) as c:check('Повторный запуск не дублирует данные',c.execute('SELECT COUNT(*) FROM OrderStatusHistory').fetchone()[0]==before)
 bad=folder/'broken';bad.mkdir();fixture(bad/'sloy.db',True);boot(bad,5186,False)
 with sqlite3.connect(bad/'sloy.db') as c:
  check('Ошибка откатывает прежнюю схему',c.execute('PRAGMA user_version').fetchone()[0]==1 and c.execute("SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%'").fetchone()[0]==4)
result={'passed':len(results),'checks':results};(root/'docs/migration-results.json').write_text(json.dumps(result,ensure_ascii=False,indent=2)+'\n');print(json.dumps(result,ensure_ascii=False,indent=2))
