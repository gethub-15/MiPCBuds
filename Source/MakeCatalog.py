"""Regenerate the embedded resource catalog from a local MiBuds checkout."""
import csv, hashlib, json, re, sys
from pathlib import Path
root=Path(sys.argv[1])
assets=root/'小米耳机弹窗资源库'
if not assets.is_dir():assets=root
def table(name):
    with (root/(name+'清单.csv')).open(encoding='utf-8-sig',newline='') as f:return list(csv.DictReader(f))
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest().upper()
items=[]
for x in table('已下载'):
    key=x['基础编号']
    zipfile=bool(x['来源链接'])
    path=(x['相对路径'] if zipfile else x['电脑GIF目录']).replace('\\','/')
    path=path.removeprefix('小米耳机弹窗资源库/')
    files=[path] if zipfile else [path+'/'+n+'.gif' for n in ('find','reset','linking','linkon')]
    hashes=[sha(assets/f) for f in files]
    if zipfile:assert hashes==[x['SHA-256'].upper()]
    urls=list(dict.fromkeys(filter(None,[x['来源链接']] if zipfile else [x['手机候选链接'],x['映射候选链接']])))
    items.append(dict(id=key,mapped=x['映射编号'],name=x['型号文件夹'],aliases=x['设备表名称']+' '+x['包内名称'],color=x['配色'],region=x['适用地区'],files=files,hashes=hashes,urls=urls,refs=[],note='',kind=''))
lookup={i['id']:i for i in items}
for x in table('未下载'):
    note=x['核对说明']
    refs=[n for n in re.findall(r'(?<![0-9A-F])(?:0201[0-9A-F]{6}|0101[0-9A-F]{4})(?![0-9A-F])',note) if n in lookup]
    if 'G10' in note:refs=['01011D05']
    if x['分类']!='缺四段':assert refs,x
    items.append(dict(id=x['基础编号'],mapped=x['映射编号'],name=x['耳机名称'],aliases='',color='',region=x['适用地区'],files=[],hashes=[],urls=list(filter(None,[x['首选链接'],x['映射链接']])),refs=refs,note=note,kind=x['分类']))
assert len(set(x['id'] for x in items))==len(items)
assert all(u.startswith('https://cdn.cnbj1.fds.api.mi-img.com/') for i in items for u in i['urls'])
Path(__file__).with_name('Catalog.json').write_text(json.dumps(items,ensure_ascii=False,indent=1),encoding='utf-8')
print(len(items),'items,',sum(bool(i['refs']) for i in items),'with references')
