from pathlib import Path
from urllib.parse import urlparse,parse_qs,unquote
import json,subprocess,os
src=Path(__file__).resolve().parent
path=src.parent/'bin'/'Tests'
path.mkdir(parents=True,exist_ok=True)
fixture=path/'responses'
fixture.mkdir(exist_ok=True)
def reply(k,tick,first,count,step):
    timestamps=[1688671200+i*step*60 for i in range(first,first+count)]
    if k:
        pairs=[[time,'100.2','101.2','99.3','100.4','100.3','1.1',17] for time in timestamps]
        return {'error':[],'result':{tick:pairs,'last':timestamps[-2]}}
    series={key:[value]*count for key,value in zip(('open','high','low','close','volume'),(100,102.4,98,101.2,105))}
    meta={'symbol':tick,'instrumentType':'EQUITY','something_unused':False}
    return {'chart':{'result':[{'meta':meta,'timestamp':timestamps,'indicators':{'quote':[series]}}],'error':None}}
for i,(pair,first,count,step) in enumerate([('XXBTZUSD',0,721,1),('XXBTZUSD',719,3,1),('XXBTZUSD',720,2,1),('XETHZUSD',0,721,240)]):
    (fixture/str(i)).write_text(json.dumps(reply(True,pair,first,count,step)))
for i,tick in enumerate(['GC=F','^GSPC','EURUSD=X','MSFT']):
    for j,step in enumerate([1,1,5,15,15,60,60,1440]):
        (fixture/str(4+i*8+j)).write_text(json.dumps(reply(False,tick,0,800,step)))
(path/'requests.txt').write_text('')
csc=Path(os.environ['WINDIR'])/'Microsoft.NET'/'Framework64'/'v4.0.30319'/'csc.exe'
subprocess.run([str(csc),'/nologo','/optimize+','/out:FixtureTest.exe',str(src/'FixtureTest.cs'),str(src.parent/'Feed.cs')],check=True,cwd=path)
subprocess.run([str(path/'FixtureTest.exe')],check=True,cwd=path,timeout=20)
kraken=[]
yahoo=[]
for url in (path/'requests.txt').read_text().splitlines():
    u=urlparse(url)
    q=parse_qs(u.query)
    interval=q['interval'][0]
    assert u.scheme=='https'
    if u.path=='/0/public/OHLC':
        assert u.hostname=='api.kraken.com'
        kraken.append((q['pair'][0],interval,q.get('since',[None])[0]))
    else:
        assert u.hostname=='query1.finance.yahoo.com'
        assert u.path.startswith('/v8/finance/chart/')
        yahoo.append((unquote(u.path.rsplit('/',1)[1]),interval,q['range'][0]))
assert kraken==[('XBTUSD','1',None),('XBTUSD','1',str(1688671200+719*60)),('XBTUSD','1',str(1688671200+720*60)),('ETHUSD','240',None)]
assert len(yahoo)==32 and {t for t,i,r in yahoo}=={'GC=F','^GSPC','EURUSD=X','MSFT'}
print('36 local mock transport requests validated, incl. incremental updates, all intervals and escaped symbols.')

