#!/usr/bin/env python3
"""Сквозные проверки реального сервера. Используйте отдельную тестовую базу."""
import sqlite3
import argparse, datetime, html, http.cookiejar, json, pathlib, re, urllib.parse, urllib.request, urllib.error, uuid
parser=argparse.ArgumentParser();parser.add_argument('--base',default='http://localhost:5181');parser.add_argument('--db');args=parser.parse_args();BASE=args.base.rstrip('/')
results=[]
class Client:
 def __init__(self):self.opener=urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
 def request(self,path,data=None):
  encoded=urllib.parse.urlencode(data,doseq=True).encode() if data is not None else None
  try:r=self.opener.open(urllib.request.Request(BASE+path,data=encoded),timeout=15)
  except urllib.error.HTTPError as ex:r=ex
  return r.status,r.read().decode('utf-8',errors='replace'),r.geturl()
 def get(self,path):return self.request(path)
 def post(self,path,data,source=None):
  page=self.get(source or path)[1];token=re.search(r'name="__RequestVerificationToken"[^>]*value="([^"]+)"',page)
  assert token, f'Нет CSRF токена: {source or path}'
  return self.request(path,dict(data, __RequestVerificationToken=html.unescape(token[1])))
 def upload(self,path,fields,content,source):
  page=self.get(source)[1];token=hidden(page,'__RequestVerificationToken');boundary='Sloy'+uuid.uuid4().hex;chunks=[]
  for key,value in dict(fields,__RequestVerificationToken=token).items():
   chunks.append(('--'+boundary+'\r\nContent-Disposition: form-data; name="'+key+'"\r\n\r\n'+str(value)+'\r\n').encode())
  chunks.append(('--'+boundary+'\r\nContent-Disposition: form-data; name="Form.Photo"; filename="photo.png"\r\nContent-Type: image/png\r\n\r\n').encode()+content+b'\r\n');chunks.append(('--'+boundary+'--\r\n').encode())
  req=urllib.request.Request(BASE+path,data=b''.join(chunks),headers={'Content-Type':'multipart/form-data; boundary='+boundary})
  try:r=self.opener.open(req,timeout=15)
  except urllib.error.HTTPError as ex:r=ex
  return r.status,r.read().decode('utf-8'),r.geturl()
def check(name,condition):
 if not condition:raise AssertionError(name)
 results.append(name);print('PASS',name)
def decoded(s):return html.unescape(s)
def login(c,email,password):return c.post('/Account/Login',{'Email':email,'Password':password})
def hidden(page,name):
 return html.unescape(re.search(r'name="'+re.escape(name)+r'"[^>]*value="([^"]*)"',page)[1])
try:
 a=Client();status,body,_=a.get('/');check('Каталог и шесть изделий',status==200 and body.count('class="product-card"')==6)
 for asset in ['/images/raspberry.jpg','/images/chocolate.jpg','/images/pistachio.jpg','/fonts/Lora.ttf','/fonts/Manrope.ttf','/css/site.css','/js/site.js']:
  status,body,_=a.get(asset);check('Локальный ресурс '+asset,status==200 and len(body)>100)
 _,body,_=a.get('/?q='+urllib.parse.quote('мАЛИНовое'));check('Поиск по кириллице без учёта регистра',body.count('class="product-card"')==1)
 _,body,_=a.get('/?category='+urllib.parse.quote('Бенто-торты'));check('Фильтр по категории',body.count('class="product-card"')==1)
 _,body,url=a.get('/Admin');check('Гость не входит в админку','/Account/Login' in url)
 status,_,_=a.request('/Account/Login',{'Email':'x@x.local','Password':'x'});check('POST без CSRF отклонён',status==400)
 email='test-'+uuid.uuid4().hex[:12]+'@example.com';password='TestClient!2026'
 fields={'Name':'Тестовый клиент','Email':email,'Phone':'+7 (900) 111-22-33','Password':password,'ConfirmPassword':password}
 status,body,url=a.post('/Account/Register',fields);check('Регистрация и вход клиента',status==200 and '/Orders' in url)
 status,_,_=a.get('/Admin');check('Клиенту запрещена админка',status==403)
 status,body,_=a.post('/Account/Profile',{'Name':'Обновлённое имя','Phone':'+7 (900) 111-22-34'});check('Редактирование профиля',status==200 and 'Обновлённое имя' in decoded(body))
 _,body,_=a.get('/Orders/Checkout?productId=1&weightGrams=2000&fillingId=1');key=hidden(body,'Form.RequestKey')
 date=(datetime.date.today()+datetime.timedelta(days=5)).isoformat()
 order={'Form.ProductId':'1','Form.FillingId':'1','Form.WeightGrams':'2000','Form.Inscription':'Проверка','Form.CustomerName':'Тестовый клиент','Form.Email':email,'Form.Phone':fields['Phone'],'Form.PickupDate':date,'Form.PickupTime':'14:00–16:00','Form.Comment':'Комментарий клиента','Form.RequestKey':key,'Total':'1'}
 bad=dict(order,**{'Form.PickupDate':datetime.date.today().isoformat()});status,body,url=a.post('/Orders/Checkout',bad,'/Orders/Checkout?productId=1');check('Слишком ранняя дата отклонена','/Success' not in url and 'Выберите дату' in decoded(body))
 bad=dict(order,**{'Form.WeightGrams':'999'});_,body,url=a.post('/Orders/Checkout',bad,'/Orders/Checkout?productId=1');check('Недопустимый вес отклонён','/Success' not in url and 'Недопустимый вес' in decoded(body))
 bad=dict(order,**{'Form.FillingId':'99999'});_,body,url=a.post('/Orders/Checkout',bad,'/Orders/Checkout?productId=1');check('Несуществующая начинка отклонена','/Success' not in url and 'Выберите доступную начинку' in decoded(body))
 status,body,url=a.post('/Orders/Checkout',order,'/Orders/Checkout?productId=1');check('Заказ создан, цена вычислена сервером',status==200 and '/Orders/Success/' in url and '3\xa0600' in decoded(body));oid=int(url.rstrip('/').split('/')[-1])
 _,_,again=a.post('/Orders/Checkout',order,'/Orders/Checkout?productId=1');check('Повторная отправка не создаёт дубликат',again==url)
 b=Client();other=dict(fields,Email='other-'+uuid.uuid4().hex[:10]+'@example.com');b.post('/Account/Register',other)
 status,_,_=b.get('/Orders/Success/'+str(oid));check('Чужой заказ скрыт',status==404)
 b.post('/Orders/Cancel',{'id':oid},'/Orders');_,body,_=a.get('/Orders');check('Чужой клиент не отменяет заказ','Ожидает подтверждения' in decoded(body))
 admin=Client();status,_,url=login(admin,'admin@sloy.local','SloyAdmin!2026');check('Вход кондитера',status==200 and url.rstrip('/').endswith('/Admin'))
 status,body,_=admin.get('/Admin/Order/'+str(oid));check('Кондитер видит заказ',status==200 and email in body)
 status,body,_=admin.post('/Admin/UpdateOrder',{'id':oid,'expected':'Новый','status':'Выдан','note':'Нельзя пропустить этап'},'/Admin/Order/'+str(oid));check('Пропуск этапов запрещён','недопустимый переход' in decoded(body))
 for before,after in [('Новый','Подтверждён'),('Подтверждён','В работе'),('В работе','Готов'),('Готов','Выдан')]:
  _,body,_=admin.post('/Admin/UpdateOrder',{'id':oid,'expected':before,'status':after,'note':'Внутренняя секретная заметка'},'/Admin/Order/'+str(oid));check('Статус '+before+' → '+after,'Статус и заметка сохранены' in decoded(body))
  if after=='Подтверждён':
   _,body,_=a.post('/Orders/Cancel',{'id':oid},'/Orders');check('Подтверждённый заказ клиент не отменяет','Заказ уже подтверждён' in decoded(body))
 _,body,_=a.get('/Orders');check('Клиент видит итоговый статус без внутренней заметки','Выдан' in decoded(body) and 'Внутренняя секретная заметка' not in decoded(body))
 neworder=dict(order,**{'Form.RequestKey':str(uuid.uuid4())});_,_,url2=a.post('/Orders/Checkout',neworder,'/Orders/Checkout?productId=1');oid2=int(url2.rstrip('/').split('/')[-1]);_,body,_=a.post('/Orders/Cancel',{'id':oid2},'/Orders');check('Клиент отменяет новую заявку','Заявка отменена' in decoded(body))
 _,body,_=admin.post('/Admin/UpdateOrder',{'id':oid,'expected':'Новый','status':'Подтверждён','note':'Устаревшая форма'},'/Admin/Order/'+str(oid));check('Устаревшая форма статуса не перезаписывает заказ','Изменение не сохранено' in decoded(body))
 product={'Form.Id':'0','Form.Name':'Тестовый десерт '+uuid.uuid4().hex[:6],'Form.Description':'Интеграционный тест','Form.Ingredients':'Молоко, яйца','Form.Category':'Торты','Form.Price':'2500','Form.Unit':'кг','Form.MinWeight':'1000','Form.LeadDays':'3','Form.Image':'/images/raspberry.jpg','Form.Active':'true'}
 _,body,url=admin.post('/Admin/Products',product,'/Admin/New');check('Кондитер создаёт изделие','/Admin/Products/' in url and 'Изделие сохранено' in decoded(body));pid=int(url.rstrip('/').split('/')[-1]);product['Form.Id']=str(pid);product['Form.Active']='false';admin.post('/Admin/Products',product,'/Admin/Products/'+str(pid));status,_,_=a.get('/Catalog/Product/'+str(pid));check('Скрытое изделие нельзя заказать',status==404)
 _,body,_=admin.upload('/Admin/Products',product,b'<script>invalid image</script>','/Admin/Products/'+str(pid));check('Поддельное фото отклонено','Загрузите фотографию PNG или JPEG' in decoded(body))
 photo=(pathlib.Path(__file__).resolve().parents[1]/'wwwroot/images/raspberry.jpg').read_bytes();_,body,_=admin.upload('/Admin/Products',product,photo,'/Admin/Products/'+str(pid));check('Загрузка настоящего фото','Изделие сохранено' in decoded(body) and '/uploads/' in body)
 original={'Form.Id':'1','Form.Name':'Малиновое облако','Form.Description':'Ваниль, крем-чиз и свежая малина','Form.Ingredients':'Мука, яйца, сливочный сыр, малина','Form.Category':'Торты','Form.Price':'1900','Form.Unit':'кг','Form.MinWeight':'1000','Form.LeadDays':'3','Form.Image':'/images/raspberry.jpg','Form.Active':'true'}
 admin.post('/Admin/Products',original,'/Admin/Products/1');_,body,_=a.get('/Orders/Success/'+str(oid));check('Старый заказ сохраняет цену при изменении каталога','3\xa0600' in decoded(body));original['Form.Price']='1800';admin.post('/Admin/Products',original,'/Admin/Products/1')
 _,body,_=admin.post('/Admin/Filling',{'Id':'0','Name':'Тестовая карамель '+uuid.uuid4().hex[:8],'ExtraPrice':'200','Active':'true'},'/Admin/Fillings');check('Кондитер добавляет начинку','Начинка сохранена' in decoded(body))
 blankorder=dict(order,**{'Form.RequestKey':str(uuid.uuid4()),'Form.Inscription':'','Form.Comment':''});status,body,blankurl=a.post('/Orders/Checkout',blankorder,'/Orders/Checkout?productId=1');check('Заказ без необязательной надписи и комментария',status==200 and '/Orders/Success/' in blankurl)
 for photo in ['for-you.jpg','jardin.jpg','lace.jpg']:
  status,body,_=a.get('/images/'+photo);check('Новая фотография '+photo,status==200 and len(body)>100)
 _,body,_=a.get('/Orders');check('История статусов доступна клиенту','История статусов' in decoded(body) and 'UTC' in body)
 restricted=dict(original,**{'Form.FillingsSpecified':'true','Form.FillingIds':['1']})
 _,body,_=admin.post('/Admin/Products',restricted,'/Admin/Products/1');check('Кондитер задаёт начинки изделия','Изделие сохранено' in decoded(body))
 _,body,_=a.get('/Catalog/Product/1');check('Карточка использует связь ProductFillings',body.count('name="fillingId"')==1)
 disallowed=dict(order,**{'Form.FillingId':'2','Form.RequestKey':str(uuid.uuid4())})
 _,body,url=a.post('/Orders/Checkout',disallowed,'/Orders/Checkout?productId=1');check('Чужая начинка изделия отклонена','/Success' not in url and 'Выберите доступную начинку' in decoded(body))
 invalidslot=dict(order,**{'Form.PickupTime':'00:00–01:00','Form.RequestKey':str(uuid.uuid4())})
 _,body,url=a.post('/Orders/Checkout',invalidslot,'/Orders/Checkout?productId=1');check('Интервал вне справочника отклонён','/Success' not in url and 'Выберите время из списка' in decoded(body))
 _,body,_=admin.post('/Admin/Products',dict(restricted,**{'Form.FillingIds':['99999']}),'/Admin/Products/1');check('Несуществующая связь начинки отклонена','Проверьте выбранные начинки' in decoded(body))
 admin.post('/Admin/Products',dict(restricted,**{'Form.FillingIds':['1','2','3']}),'/Admin/Products/1')
 odd=dict(original,**{'Form.Price':'1803'});admin.post('/Admin/Products',odd,'/Admin/Products/1')
 half=dict(order,**{'Form.WeightGrams':'1500','Form.RequestKey':str(uuid.uuid4())})
 _,body,url=a.post('/Orders/Checkout',half,'/Orders/Checkout?productId=1');check('Округление половины рубля совпадает с интерфейсом','/Success/' in url and '2\xa0705' in decoded(body))
 admin.post('/Admin/Products',original,'/Admin/Products/1')
 if args.db:
  with sqlite3.connect(args.db) as db:
   db.execute('PRAGMA foreign_keys=ON')
   tables={r[0] for r in db.execute("SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%'")}
   expected={'Users','Roles','UserRoles','Categories','Products','ProductImages','Fillings','ProductFillings','Orders','OrderItems','OrderStatuses','OrderStatusHistory','PickupSlots'}
   check('Ровно 13 прикладных таблиц',tables==expected)
   check('Все 13 таблиц используются',all(db.execute('SELECT COUNT(*) FROM '+t).fetchone()[0]>0 for t in expected))
   check('Версия схемы 2',db.execute('PRAGMA user_version').fetchone()[0]==2)
   check('Целостность внешних ключей',db.execute('PRAGMA foreign_key_check').fetchall()==[])
   history=db.execute('SELECT s.Name FROM OrderStatusHistory h JOIN OrderStatuses s ON s.Id=h.StatusId WHERE OrderId=? ORDER BY h.Id',(oid,)).fetchall()
   check('В БД полная последовательность новых статусов',[r[0] for r in history]==['Новый','Подтверждён','В работе','Готов','Выдан'])
   check('История содержит автора изменений',db.execute('SELECT COUNT(*) FROM OrderStatusHistory WHERE OrderId=? AND ChangedByUserId IS NOT NULL',(oid,)).fetchone()[0]==5)
   check('Заявка связана с позицией заказа',db.execute('SELECT COUNT(*) FROM OrderItems WHERE OrderId=?',(oid,)).fetchone()[0]==1)
   check('Роль берётся из связанных таблиц',db.execute("SELECT r.Code FROM Users u JOIN UserRoles ur ON ur.UserId=u.Id JOIN Roles r ON r.Id=ur.RoleId WHERE u.Email=?",(email,)).fetchone()[0]=='Customer')
   rejected=False
   try:db.execute('INSERT INTO ProductFillings VALUES(999999,1)')
   except sqlite3.IntegrityError:rejected=True
   check('БД запрещает связь с отсутствующим изделием',rejected)
 status,_,_=a.get('/images/does-not-exist.png');check('Неизвестный ресурс возвращает 404',status==404)
 result={'passed':len(results),'checks':results};(pathlib.Path(__file__).resolve().parents[1]/'docs/e2e-results.json').write_text(json.dumps(result,ensure_ascii=False,indent=2)+'\n');print(json.dumps(result,ensure_ascii=False,indent=2))
except Exception as error:
 print('FAIL',str(error));print(json.dumps({'passed':len(results),'failed':str(error)},ensure_ascii=False));raise
