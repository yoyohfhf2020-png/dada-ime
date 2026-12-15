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
get_option = bind('GetOption',I,SID,S)
set_option = bind('SetOption',None,SID,S,I)
commit = bind('GetCommit',I,SID,POINTER(Commit))
free_commit = bind('FreeCommit',I,POINTER(Commit))
context = bind('GetContext',I,SID,POINTER(Context))
free = bind('FreeContext',I,POINTER(Context))
def page_state():
    c = Context(sizeof(Context)-4)
    assert context(s,byref(c))
    items = [(c.menu.items[i].text.decode(), (c.menu.items[i].note or b'').decode()) for i in range(c.menu.count)]
    preedit = (c.comp.preedit or b'').decode()
    number, last = c.menu.number, bool(c.menu.last)
    free(byref(c))
    return preedit, items, number, last

def snapshot():
    return page_state()[:2]

def read():
    preedit, items = snapshot()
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

def change_mode(value):
    # Model the app updating its preference while the same engine session runs.
    assert value in (b'D',b'S',b'T')
    with (test/'DaDa.script').open('r+b') as handle:
        assert handle.read() in (b'DaDa/1:D',b'DaDa/1:S',b'DaDa/1:T')
        handle.seek(7)
        handle.write(value)

def check_script(scheme):
    change_mode(b'S')
    assert typein('wangluo ')=='网络'
    change_mode(b'T')
    assert typein('wangluo ')=='網絡' and typein('shurufa.')=='輸入法。'
    assert typein('gmail!')=='gmail！'
    for current,target,mode,output in [('繁体','简体',b'S','网络'),('简体','繁体',b'T','網絡')]:
        assert process(s,0xffc1,0)  # F4
        caption,rows=snapshot()
        assert '达达' in caption and len(rows)==7 and rows[3]==(current,'→ '+target), rows
        assert process(s,ord('4'),0) and get()=='' and snapshot()==('',[])
        assert (test/'DaDa.script').read_bytes()==b'DaDa/1:'+mode
        assert typein('wangluo ')==output
    assert select(s,scheme) and typein('wangluo ')=='網絡'
    assert process(s,ord('4'),5) and typein('wangluo ')=='网络'
    assert (test/'DaDa.script').read_bytes()==b'DaDa/1:S'
    # A menu click must not replace a candidate already being edited.
    typein('wangluo')
    change_mode(b'T')
    assert process(s,32,0) and get()=='网络'
    assert typein('wangluo ')=='網絡'
    print('PASS one-click script switch, F4, persistence and in-progress input',flush=True)

def check_mixed_input(traditional):
    assert not get_option(s,b'ascii_mode') and not get_option(s,b'ascii_punct')
    for word in ('gmail','hello','world','google','python','iphone','windows','github','wechat','chatgpt'):
        assert typein(word)==''
        _,rows=snapshot()
        assert rows[0][0]==word and rows[0][1].strip()=='英文', (word,rows)
        assert sum(text==word for text,_ in rows)==1
        if word in ('gmail','hello'):
            assert len(rows)>1 and rows[1][0]!=word
            assert ctrl_y() and snapshot()[1]==rows
        assert process(s,32,0) and get()==word
    for keys,first in [('you','有'),('ni','你'),('women','我們' if traditional else '我们')]:
        typein(keys)
        _,rows=snapshot()
        assert rows[0][0]==first and rows[2][0]==keys, (keys,rows)
        assert process(s,ord('3'),0) and get()==keys
    for keys in ('nihao','qzxqzx','helloxyz'):
        typein(keys)
        assert not any(note.strip()=='英文' for _,note in snapshot()[1])
    typein('gmail')
    assert process(s,0xff08,0) and all(text!='gmail' for text,_ in snapshot()[1])
    assert process(s,ord('l'),0) and snapshot()[1][0][0]=='gmail'
    assert process(s,ord('1'),0) and get()=='gmail'
    typein('hello')
    assert process(s,0xff1b,0) and get()=='' and snapshot()==('',[])
    assert typein("xi'an ")=='西安'
    print('PASS English matches, Chinese ranking, editing and pinyin delimiter',flush=True)

def check_paging():
    def page(key, expected):
        code = ord(key) if isinstance(key, str) else key
        assert process(s,code,0) and get()==''
        state = page_state()
        assert state[1] and state[2]==expected, (key,expected,state)
        process(s,code,1<<30)
        assert get()=='' and page_state()==state
        return state

    # The two Luna schemas share learning. Keep these selections away from the ranking fixtures.
    for n in range(1,8):
        assert typein('mi')==''
        choices=snapshot()[1]
        assert len(choices)==7
        assert process(s,ord(str(n)),0) and get()==choices[n-1][0] and snapshot()==('',[])
    assert typein('mi')==''
    first = page_state()
    assert len(first[1])==7 and first[2:]==(0,False) and page('-',0)==first
    second = page('=',1)
    assert len(second[1])==7 and first[1]!=second[1]
    page('=',2)
    assert page('-',1)==second and page('-',0)==first
    assert page(0xff56,1)==second and page(0xff55,0)==first  # Page Down, Page Up
    assert page('=',1)==second
    assert process(s,ord('7'),0) and get()==second[1][6][0] and snapshot()==('',[])
    assert typein('-= ')=='-=' and snapshot()==('',[])

    assert typein('mi')==''
    state = page_state()
    while not state[3]:
        assert state[2]<100
        state = page('=',state[2]+1)
    assert page('=',state[2])==state
    assert process(s,32,0) and get()==state[1][0][0] and snapshot()==('',[])

    # Comma and period commit the selected word even after moving off page one.
    for key,mark in [(',', '，'), ('.', '。')]:
        assert typein('mi')==''
        current = page('=',1)[1][0][0]
        assert process(s,ord(key),0) and get()==current+mark and snapshot()==('',[])
    assert typein('gmail')==''
    page('=',1)
    assert page('-',0)[1][0][0]=='gmail'
    assert process(s,ord('+'),1) and get()=='gmail+' and snapshot()==('',[])
    assert typein('nihao')=='' and ctrl_y()
    page('=',1)
    assert page('-',0)[1][0][0]=='Hello'
    assert process(s,32,0) and get()=='Hello' and snapshot()==('',[])
    print('PASS -/= paging, seven candidates, seventh selection, page boundaries and translated candidates',flush=True)

def check_punctuation():
    # Cover all 32 punctuation keys with Weasel's shifted keysyms.
    direct = {',':'，','.':'。',';':'；','-':'-',"'":'‘','!':'！','?':'？',':':'：',
              '(':'（',')':'）','^':'……','&':'&','_':'——','+':'+','"':'“'}
    # The normal slash order is adjusted. Other alternatives come from symbols.yaml.
    menus = {'/':'/、､／÷','\\':'、\\＼','[':'「【〔［〚〘',']':'」】〕］〛〙',
             '=':'=々〃',chr(96):chr(96)+'‵‶‷′″‴','{':'『〖｛','}':'』〗｝',
             '<':'《〈«‹⟨˂˱','>':'》〉»›⟩˃˲','~':'~～˜˷ⸯ≈≋','|':'·・|｜§¦‖',
             '@':'@©®℗','#':'#№','$':'￥$€£¥¢¤','%':'%％°℃‰‱℉','*':'*＊·・×※❂'}
    assert len(direct.keys() | menus.keys())==32
    for key in [*direct,*menus]:
        mod = 0 if key in ",.;/\\[]-='" + chr(96) else 1
        if mod: process(s,0xffe1,0)  # Shift_L down
        assert process(s,ord(key),mod)
        output=get()
        process(s,ord(key),mod | (1<<30))
        if mod: process(s,0xffe1,mod | (1<<30))
        assert not get_option(s,b'ascii_mode') and get()=='', key
        if key in menus:
            state=snapshot()
            assert output=='' and [text for text,_ in state[1]]==list(menus[key]), (key,state)
            assert ctrl_y() and snapshot()==state  # Do not translate punctuation.
            assert process(s,32,0) and get()==menus[key][0], key
        else:
            assert output==direct[key], (key,output)
        assert snapshot()==('',[]), key
    assert typein("'\"")=='’”'
    for keys,want in [('nihao.','你好。'),('nihao,','你好，'),('hello!','hello！'),
                      ('gmail?','gmail？'),('nihao/ ','你好/'),('nihao -','你好-'),
                      ('nihao1= ','你好='),('nihao[2','你好【'),('nihao1.','你好。'),
                      ('nihao+','你好+'),('nihao*5','你好×'),('nihao#2','你好№'),
                      ('nihao~2','你好～'),('nihao @2','你好©'),('// ','、'),
                      ('1/ 2+3-2* 1= 1.5','1/2+3-2*1=1.5'),
                      ('"nihao"','“你好”'),("'nihao '",'‘你好’'),('3.14','3.14')]:
        got=typein(keys)
        assert got==want and snapshot()==('',[]), (keys,got,snapshot())
    assert typein('/fh')=='' and snapshot()[1][0][0]=='©'
    first=page_state()
    assert process(s,ord('='),0) and get()=='' and page_state()[2]==1
    assert process(s,ord('-'),0) and get()=='' and page_state()==first
    assert process(s,ord('7'),0) and get()==first[1][6][0] and snapshot()==('',[])
    assert typein('/1')=='' and snapshot()[1][0][0]=='一'
    assert process(s,0xff1b,0) and get()=='' and snapshot()==('',[])
    typein('nihao')
    assert ctrl_y() and process(s,ord('!'),1) and get()=='Hello！'
    typein('hao')
    second=snapshot()[1][1][0]
    assert process(s,0xff54,0) and process(s,ord('.'),0) and get()==second+'。'
    for address in ('hello@example.com','linming@example.com','www.example.com','https://example.com',
                    'me@example-site.com','https://example.com/~me?q=a-b#test'):
        assert typein(address)==''
        assert snapshot()[1]==[] and process(s,0xff0d,0) and get()==address
    assert process(s,ord('.'),4) and get_option(s,b'ascii_punct')
    assert typein('nihao.!?[]/=+-*#@~')=='你好.!?[]/=+-*#@~' and snapshot()==('',[])
    assert typein('ni=-')=='' and snapshot()[1] and page_state()[2]==0
    assert process(s,0xff1b,0) and snapshot()==('',[])
    assert process(s,ord('.'),4) and not get_option(s,b'ascii_punct')
    set_option(s,b'full_shape',1)
    assert typein('.,/ = +-')=='。，／＝＋－' and snapshot()==('',[])
    set_option(s,b'full_shape',0)
    set_option(s,b'ascii_mode',1)
    assert typein('hello![]/=+-*#@~.,')=='hello![]/=+-*#@~.,' and snapshot()==('',[])
    set_option(s,b'ascii_mode',0)
    print('PASS 32 punctuation keys, native menus, slash priority, symbol paging, addresses and modes',flush=True)

t=Traits(sizeof(Traits)-4,str(base/'data').encode(),str(test).encode(),b'DaDa',b'DaDa',b'1',b'rime.dada',None,2,b'')
setup(byref(t))
init(byref(t))
try:
    if not (test/'build/default.yaml').exists():
        if maint(1): join()
        print('weasel',deploy(b'weasel.yaml',b'config_version'),flush=True)
    style = (test/'build/weasel.yaml').read_text(encoding='utf-8').splitlines()
    assert '  horizontal: true' in style and '    max_width: 0' in style
    print('PASS single horizontal Weasel row',flush=True)
    for name in ['dada_wanxiang','luna_pinyin_simp','luna_pinyin']:
        yaml = (test / 'build' / (name + '.schema.yaml')).read_text(encoding='utf-8')
        assert '  icon: DaDa.ico' in yaml and '  ascii_icon: DaDa.ico' in yaml
        assert '  input_version: 3' in yaml.splitlines()
        assert '  page_size: 7' in yaml.splitlines()
    s=create()
    assert s
    for scheme in [b'dada_wanxiang', b'luna_pinyin_simp', b'luna_pinyin']:
        print(scheme,flush=True)
        change_mode(b'D')
        assert select(s,scheme)
        check_mixed_input(scheme==b'luna_pinyin')
        check_punctuation()
        check_paging()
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
        check_script(scheme)
    change_mode(b'S')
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
