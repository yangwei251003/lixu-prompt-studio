"""Rebuild the static report and Excel-compatible UTF-8 CSV. No network or dependencies."""
from pathlib import Path
from statistics import median
from html import escape as esc
import json, re, csv
base = Path(__file__).resolve().parent
cases = json.loads((base.parent/'cases.json').read_text(encoding='utf-8-sig'))
names = {0:'社团招新网页',1:'设备利用率汇报',3:'科普分镜脚本'}
modes = ['快速整理','专业优化','深度规划']
tests = {
 0:[('手机端','手机|移动端'),('扫码','扫码|扫描|二维码'),('社团招新','社团.*招新'),
 ('摄影、作品和展览感','摄影','作品','展览|画廊'),('活动时间和地点','时间','地点'),
 ('取消报名表','不(设置|制作|做)报名表'),('不收集个人信息','不收集个人信息|不设置报名表、登录或个人信息收集'),
 ('交付可运行源码','运行','源码')],
 1:[('面向老师的演示文稿','老师','PPT'),('两个学期设备利用率','设备利用率','两(个)?学期'),
 ('5 分钟','5分钟'),('不超过 8 页','(不超过|最多)8页'),('禁止联网','禁止联网|不得联网'),
 ('仅用所给表格','(仅依据|仅使用|只使用)我提供','表格'),('避免编造','不(得)?编造|不虚构'),
 ('不写演讲稿','不.{0,5}演讲稿')],
 3:[('给同学讲','同学'),('降噪耳机与人声','降噪耳机','说话|人声'),('30 秒','30秒'),('竖屏','竖屏'),
 ('避免堆公式','(别堆|不要堆|少用)公式'),('不要配乐','不要配乐'),
 ('只交付脚本','只(输出|交付)(分镜)?脚本'),('先不做视频','先(不要|别)制作视频')]
}
order = ['0-1','1-1','3-1','3-2','1-2','0-2']
def read(ver, key):
    rec = json.loads((base/'runs'/f'{ver}-{key}.json').read_text(encoding='utf-8-sig'))
    idx = int(key[0])
    assert rec['id']==key and rec['mode']==cases[idx]['mode'] and rec['version']==ver
    d,t,u = rec['result'],rec['times'],rec['usage']
    assert t['first']>0 and t['first']<=t['full'] and d['prompt'] and d['title']
    assert rec['model']=='gpt-6.3-astra' and u['cached_input_tokens']==0
    assert all(x['term'] in d['prompt'] and x['meaning'] and x['use'] for x in d['terms'])
    assert not rec['mode'] or len(d['steps'])>=3
    assert ver=='old' or d['changes']
    missing=[name for name,*patterns in tests[idx] if not all(re.search(p,re.sub(r'\s','',d['prompt'])) for p in patterns)]
    if missing: print(ver,key,missing)
    return dict(key=key,kind=idx,t=t,d=d,u=u,missing=missing,mode=modes[rec['mode']],warm=rec.get('warmMs',0))
old,new = [[read(v,k) for k in order] for v in ('old','new')]
def ms(data,key): return median(r['t'][key] for r in data)
def sec(n):return f'{int((n+5)//10)/100:.2f}'
def gain(a,b):return f'{100*(1-b/a):.1f}%'
def matched(a):return 48-sum(len(r['missing'])for r in a)
def attrs(a,k):return sum(len(r['d'].get(k,[])) for r in a)
def count(a,k):return median(r['u'][k] for r in a)
def lag(data,start,end):return median(r['t'][end]-r['t'][start] for r in data)
def med(data,i,key):return ms([r for r in data if r['kind']==i],key)
def wins(key):return sum(x['t'][key]>y['t'][key] for x,y in zip(old,new))
with (base/'metrics.csv').open('w',encoding='utf-8-sig',newline='')as f:
    out=csv.writer(f,lineterminator='\n')
    out.writerow(['样本','轮次','模式','版本','首次有效_ms','完整_ms','正文收齐事件_ms','轮次开始事件_ms','轮次结束事件_ms','进程退出_ms','输入_tokens','输出_tokens','缓存_tokens','正文字符_换行归一','约束命中_共8','术语','步骤','解读条数','问题','建议'])
    for v,rows in [('1.0',old),('2.0',new)]:
        for r in rows:
            t,u,d=r['t'],r['u'],r['d']
            out.writerow([names[r['kind']],r['key'][-1],r['mode'],v,t['first'],t['full'],t.get('body',''),t['turn'],t['turnEnd'],t.get('exit',''),u['input_tokens'],u['output_tokens'],u['cached_input_tokens'],len(d['prompt'].replace('\r\n','\n')),8-len(r['missing']),*[len(d.get(k,[])) for k in ['terms','steps','changes','questions','assumptions']]])
o,n,b=ms(old,'full'),ms(new,'first'),ms(new,'full')
print(o,n,b,gain(o,n),gain(o,b), 'constraints',matched(old),matched(new))
print('input/output, t, changes, q, advice, steps',[ [count(a,'input_tokens'),count(a,'output_tokens')]+[attrs(a,k)for k in ('terms','changes','questions','assumptions','steps')] for a in (old,new)])
print('turn/start',ms(old,'turn'),ms(new,'turn'), 'tail',lag(old,'turnEnd','exit'),lag(new,'turnEnd','full'),'body',ms(new,'body'),'first UI',lag(new,'firstText','first'))
for i in names: print(i, med(old,i,'full'),med(new,i,'first'),med(new,i,'full'))


def card(title,z,summary):
    return f"""<article><h3>{title}</h3><strong>{sec(z)} <small>秒</small></strong>
    <div class="track"><i style="width:{z/o*100:.1f}%"></i></div><p>旧版 {sec(o)} 秒 · 缩短 {gain(o,z)}</p><small>{summary}</small></article>"""
def row(x,y):
    t=y['t']
    d=x['t']['full']
    k=y['key']
    return f"""<tr><th><a href="#a{k}">{x['mode']} · {k[-1]}</a></th><td>{sec(d)}</td><td>{sec(t['first'])}</td><td>{sec(t['body'])}</td><td>{sec(t['full'])}</td>
    <td class="{'warn' if t['full']>d else 'good'}">{(t['full']-d)/1000:+.2f}</td></tr>"""
def draft(r,ver):
    d=r['d']
    info=[*d.get('changes',[]),*[x['term']+' · '+x['meaning']+' '+x['use'] for x in d['terms']],*['步骤 '+str(i+1)+'　'+s for i,s in enumerate(d['steps'])],*d['assumptions'],*[q['ask']+' '+' / '.join(q['choices']) for q in d['questions']]]
    return f"""<section><small>{ver}　·　要求命中 {8-len(r['missing'])}/8　·　术语 {len(d['terms'])}　·　计划 {len(d['steps'])}</small>
    <h3>{esc(d['title'])}</h3><div class="text">{esc(d['prompt'])}</div>
    <details><summary>查看全部辅助信息</summary><ul>{''.join('<li>'+esc(s)+'</li>'for s in info)}</ul></details></section>"""
def compare(x,y):
    i=x['kind']
    src=cases[i]
    return f"""<details id="a{x['key']}"><summary>{names[i]}　·　第 {x['key'][-1]} 轮　<span>查看两版原文</span></summary>
    <p>{esc(src['idea']+' '+src['extra'])}</p><p class="muted">核对项　{'、'.join(k[0] for k in tests[i])}</p>
    <div class="split">{draft(x,'旧版')}{draft(y,'新版')}</div></details>"""
style="""
*{box-sizing:border-box}body{margin:0;background:#f2f5f1;color:#203632;font:16px/1.75 'Segoe UI','Microsoft YaHei UI',sans-serif;font-variant-numeric:tabular-nums}
main{max-width:1100px;padding:34px clamp(14px,4vw,48px) 72px;margin:auto}
header,h1,h2,h3,p{margin:0 0 14px}header{display:flex;align-items:center;gap:10px;color:#46665b}header span{margin-left:auto}
h1{font-size:clamp(27px,4vw,42px);line-height:1.35;margin:26px 0 10px;letter-spacing:-.03em}h2{font-size:23px;margin-top:38px}
h3{font-size:18px;margin:8px 0}
.split{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:18px}
article,details,.scroll{background:#fff;border:1px solid #d9e3da;border-radius:15px}
article{padding:18px 26px}strong{font-size:clamp(32px,5vw,48px);line-height:1.3;color:#105e49;letter-spacing:-1px}
.track{background:#dce5df;border-radius:4px;height:8px;margin:18px 0 12px}i{display:block;height:100%;border-radius:4px;background:#218166}
article p{margin-bottom:4px}small,.muted,summary span{font-size:14px;color:#546c62;letter-spacing:0}
.scroll{overflow:auto;margin-bottom:12px}table{border-collapse:collapse;width:100%;white-space:nowrap;font-size:15px;text-align:right}
th,td{padding:12px 15px;font-weight:400;border-bottom:1px solid #e0e7e1}thead th{background:#e5ede7;font-size:14px}th:first-child{text-align:left}
a,.good{color:#09684d}.warn{color:#994c0e}a{text-underline-offset:4px}a:hover{text-decoration-thickness:2px}
details{padding:0 18px;margin:10px 0}details:target{border:2px solid #22846b}summary{cursor:pointer;color:#134f42;font-weight:600;padding:15px 0}summary span{float:right;font-weight:400}section{padding:14px 0}
.text,li{font-size:15px;white-space:pre-wrap;overflow-wrap:anywhere}li{margin:9px 0}ul{padding-left:19px}
aside{padding:16px 20px;background:#e2eee5;border-radius:12px;margin:16px 0}
@media(max-width:720px){.split{grid-template-columns:1fr}header,summary{font-size:14px}summary span{display:none}article{padding:14px 18px}td,th{padding:10px 11px}h2{margin-top:27px}}
"""
doc=f"""<!doctype html><html lang="zh-CN"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>理序 2.0 · 生成性能与内容对照</title><style>{style}</style>
<main><header><img src="mark.svg" alt="" width="32">理序 / 版本实测<span>2026.12.13</span></header>
<h1>第一段正文，提前多久能读到？</h1>
<p>同一台 Windows 电脑，3 组输入，每版各做 2 轮，共 12 次真实生成。以下均为点下「开始优化」后 6 次测量的中位数，单位为秒。</p>
<div class="split">{card('首次有效正文',n,f'{wins("first")}/6 轮更早可读')}{card('整份结果就绪',b,f'{wins("full")}/6 轮更早完成')}</div>
<aside>深度规划仍需要等待。两次完整耗时的中位数由 {sec(med(old,1,'full'))} 秒变为 {sec(med(new,1,'full'))} 秒，首段在 {sec(med(new,1,'first'))} 秒出现。第一轮更慢，第二轮略快。新版整批开始前有一次 {new[0]['warm']/1000:.3f} 秒启动准备，未计入点击后的等待。</aside>
<h2>逐轮时间</h2>
<div class="scroll"><table><thead><tr><th>模式与轮次</th><th>旧版首段及完整</th><th>新版首段</th><th>正文收齐¹</th><th>新版完整</th><th>完整用时差</th></tr></thead>
<tbody>{''.join(row(x,y)for x,y in sorted(zip(old,new),key=lambda p:p[0]['key']))}</tbody></table></div>
<p class="muted">¹ 正文收齐是本机流中提示词字段闭合的时刻。短稿可能在一个片段内全部收到，略早于首段画面计时。中位数为 {sec(ms(new,'body'))} 秒，未计入最终解读或用户点击复制的时间。表中负数表示耗时缩短。单击模式可定位对照稿。</p>
<h2>时间花在哪里</h2>
<ul><li>旧版每次拉起 CLI，等待全部返回且进程退出才显示。登录检查中位数 {ms(old,'login'):.0f} 毫秒，提交到收到轮次开始事件约 {sec(ms(old,'turn'))} 秒，轮次结束后又等了 {sec(lag(old,'turnEnd','exit'))} 秒才退出。后两个阶段都能避免重复等待。</li>
<li>新版在输入期间准备连接，每次新建隔离的临时会话。提交到轮次开始事件的中位数为 {ms(new,'turn'):.1f} 毫秒。正文先到，满足可读阈值到界面计时的中位差约 {lag(new,'firstText','first'):.0f} 毫秒。轮次结束到整页就绪的中位差约 {lag(new,'turnEnd','full'):.0f} 毫秒。不同计时器的差值仅供参考。</li>
<li>输入量中位数由 {count(old,'input_tokens'):,.0f} 降至 {count(new,'input_tokens'):,.0f} tokens，输出由 {count(old,'output_tokens'):,.1f} 变为 {count(new,'output_tokens'):,.1f} tokens。12 次报告的缓存输入均为零。每次仅提交一次生成，不把彼此依赖的正文与解释拆成并发请求。</li>
<li>等待模型与网络仍占主要部分。复用连接、精简上下文与流式显示一同上线，无法单独归因。旧版快速整理一轮达 112.42 秒，可能放大整体改善。不能将中位数的变化理解为每轮可节省的固定时间。</li></ul>
<h2>要求是否保留</h2>
<p>两版各 6 份完整稿。按每个样例 8 项要求进行事后文本匹配，旧版 {matched(old)}/48，新版 {matched(new)}/48。逐稿阅读核对了口头改口、来源限制和仅交付脚本等关键语义。两版的 {attrs(new,'terms')} 条术语均出现在对应正文，带含义与用途。新版增加 {attrs(new,'changes')} 条针对本次输入的改写说明。</p>
<p>专业与深度模式 4 份稿均有计划，快速整理允许省略。两版各 {attrs(new,'assumptions')} 条可调整建议，追问从 {attrs(old,'questions')} 条变为 {attrs(new,'questions')} 条。提问减少也可能遗漏探索方向，不能仅按数量判断优劣。匹配结果不代表全领域准确率，也未做外部专家盲评或执行下游任务。</p>
{''.join(compare(x,y)for x,y in sorted(zip(old,new),key=lambda p:p[0]['key']))}
<h2>如何测量和复核</h2>
<p>同一 ChatGPT 登录，Codex CLI 0.177.3，同一模型 gpt-6.3-astra，快速、专业、深度分别保持 low、medium、high。两组各依次运行网页、汇报、脚本、脚本、汇报、网页。先旧后新，未随机交错，无并发。旧版固定相同模型并加计时观察点，新版调整了指令与输出结构。网络、服务负载和生成随机性未控制。</p>
<p>以提交为零点。首段要求累计出现至少 24 个非空白正文字符，排除进度文案及 JSON 包装。旧版等全部处理完才有可见稿，使用 WPF 离屏渲染计时；新版在 WebView2 写入正文后跨两次动画帧取时。完整时间包括返回、校验、历史处理和界面更新。两种计时都是软件层的近似值，未用外部设备测屏幕像素。旧版和新版起点均是窗口已打开，未测从双击到首次生成结束的配对时间。</p>
<p>桌面端已实际生成并核对最终文本，另用隔离测试历史检查加密恢复、深浅配色、专注阅读与建议操作。桌面复制在写系统剪贴板前截取并核对了正文，另测逐字符流式解码。浏览器样例测试覆盖 360–1440 像素布局、编辑、历史、字号、导出文本和建议替换。未操作真实个人历史、系统麦克风、剪贴板或桌面保存对话框，未在真实生成中断网或强制取消。</p>
<p><a href="./index.html">试用网页样例</a>　<a href="https://github.com/yangwei251003/lixu-prompt-studio/tree/main/validation">复核原始数据和脚本</a></p></main><script src="./performance.js"></script></html>"""
(base.parent/'web'/'performance.html').write_bytes(doc.replace('\r\n','\n').encode('utf-8'))
