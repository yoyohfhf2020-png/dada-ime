"""Exercise the installed librime engine, isolated from the live profile and keyboard.
Reference https://github.com/rime/librime/blob/1.13.1/src/rime_api.h
"""
from ctypes import (CDLL, Structure, POINTER, byref, sizeof, c_int as I,
                    c_char_p as S, c_void_p as P, c_size_t as SID)
import os
import sys
import time
from pathlib import Path

class Traits(Structure):
    _fields_ = [('size', I), ('data', S), ('user', S), ('name', S), ('code', S), ('version', S),
                ('app', S), ('modules', P), ('level', I), ('log', S), ('pre', S), ('stage', S)]
class Candidate(Structure):
    _fields_ = [('text', S), ('note', S), ('extra', P)]
class Menu(Structure):
    _fields_ = [('size', I), ('number', I), ('last', I), ('index', I), ('count', I),
                ('items', POINTER(Candidate)), ('keys', S)]
class Composition(Structure):
    _fields_ = [('length', I), ('cursor', I), ('start', I), ('end', I), ('preedit', S)]
class Context(Structure):
    _fields_ = [('size', I), ('comp', Composition), ('menu', Menu), ('preview', S), ('labels', P)]
class Commit(Structure):
    _fields_ = [('size', I), ('text', S)]

base = Path(os.environ['ProgramFiles']) / 'Rime/weasel-0.17.4'
test = Path(sys.argv[1]).resolve()
assert (test / 'dada-test-only').is_file() and test != Path(os.environ['APPDATA'])/'Rime'
lib = CDLL(str(base / 'rime.dll'))
def bind(name, result, *args):
    fun = getattr(lib, 'Rime' + name)
    fun.restype = result
    fun.argtypes = args
    return fun
setup = bind('Setup',None,POINTER(Traits))
init = bind('Initialize',None,POINTER(Traits))
stop = bind('Finalize',None)
maint = bind('StartMaintenance',I,I)
join = bind('JoinMaintenanceThread',None)
deploy = bind('DeployConfigFile',I,S,S)
create = bind('CreateSession',SID)
destroy = bind('DestroySession',I,SID)
select = bind('SelectSchema',I,SID,S)
clear = bind('ClearComposition',None,SID)
process = bind('ProcessKey',I,SID,I,I)
commit = bind('GetCommit',I,SID,POINTER(Commit))
free_commit = bind('FreeCommit',I,POINTER(Commit))
context = bind('GetContext',I,SID,POINTER(Context))
free = bind('FreeContext',I,POINTER(Context))
def read():
    c = Context(sizeof(Context)-4)
    assert context(s,byref(c))
    items = [(c.menu.items[i].text.decode(), (c.menu.items[i].note or b'').decode()) for i in range(c.menu.count)]
    preedit = (c.comp.preedit or b'').decode()
    free(byref(c))
    print(preedit,items,flush=True)
    return items

def get():
    v = Commit(sizeof(Commit)-4)
    if not commit(s,byref(v)): return ''
    text = v.text.decode()
    free_commit(byref(v))
    return text

def typein(keys):
    clear(s)
    get()
    output = ''
    for k in keys:
        handled = process(s,ord(k.lower()),1 if k.isupper() else 0) if not k.isupper() else process(s,ord(k),1)
        output += get()
        if not handled: output += k
    return output

def ctrl_y():
    return process(s,ord('y'),4)

t=Traits(sizeof(Traits)-4,str(base/'data').encode(),str(test).encode(),b'DaDa',b'DaDa',b'1',b'rime.dada',None,2,b'')
setup(byref(t))
init(byref(t))
try:
    if not (test/'build/default.yaml').exists():
        if maint(1): join()
        print('weasel',deploy(b'weasel.yaml',b'config_version'),flush=True)
    for name in ['dada_wanxiang','luna_pinyin_simp','luna_pinyin']:
        yaml = (test / 'build' / (name + '.schema.yaml')).read_text(encoding='utf-8')
        assert '  icon: DaDa.ico' in yaml and '  ascii_icon: DaDa.ico' in yaml
    s=create()
    assert s
    for scheme in [b'dada_wanxiang', b'luna_pinyin_simp', b'luna_pinyin']:
        print(scheme,flush=True)
        assert select(s,scheme)
        if scheme == b'dada_wanxiang':
            for keys, word in [('wanxiangpinyin','万象拼音'), ('kuajingdianshang','跨境电商'),
                               ('dayuyanmoxing','大语言模型')]:
                typein(keys)
                assert word in [row[0] for row in read()]
        typein('nihao')
        assert read()[0][0]=='你好'
        assert ctrl_y()
        rows=read()
        assert rows[0][0]=='Hello' and rows[1][0]=='你好', rows
        process(s,32,0)
        assert get()=='Hello'
        typein('nihao')
        assert read()[0][0]=='你好'
        process(s,32,0)
        assert get()=='你好'
        typein('nihao')
        assert ctrl_y()
        assert ctrl_y()
        assert read()[0][0]=='你好'
        typein('nihao')
        assert ctrl_y()
        process(s,0xff1b,0)
        typein('nihao')
        assert read()[0][0]=='你好'
        typein('yangrong')
        rows=read()
        if rows[0][0] in ('羊绒','羊絨'):
            assert ctrl_y() and read()[0][0]=='Cashmere'
        typein('wangluo')
        rows=read()
        assert rows[0][0] == ('網絡' if scheme==b'luna_pinyin' else '网络')
        typein('hello')
        process(s,0xff0d,0)
        assert get()=='hello'
        txt=typein('iPhone')
        handled=process(s,32,0)
        txt += get()
        print('iPhone',repr(txt),flush=True)
        assert txt == 'iPhone'
        typein('nihao')
        ctrl_y()
        assert read()[0][0]=='Hello'
        process(s,ord('2'),0)
        assert get()=='你好'
    if len(sys.argv)>2:
        assert select(s,b'dada_wanxiang')
        typein('zhongguo')
        assert read()[0][0]=='中国'
        assert ctrl_y()
        read()
        for _ in range(70):
            time.sleep(.35)
            ctrl_y()
            rows=read()
            if rows[0][1].strip()=='AI': break
        assert rows[0][0]=='China' and rows[0][1].strip()=='AI' and rows[1][0]=='中国'
        process(s,32,0)
        assert get()==rows[0][0]
    destroy(s)
    print("PASS Rime",flush=True)
finally:
    stop()
