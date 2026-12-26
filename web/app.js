'use strict';
(()=>{
const $=s=>document.querySelector(s), $$=s=>[...document.querySelectorAll(s)];
const native=location.origin==='https://lixu.invalid' && window.chrome?.webview, demo=!native;
const paths={
 photo:'M4 4h16v16H4zM4 17l6-6 5 5 2-2 3 3M16 8a1 1 0 1 1-2 0 1 1 0 1 1 2 0',
 pen:'M14 5l5 5M4 20l5-1L21 7l-5-5L4 14zM13 20h8',
 history:'M3 11a9 9 0 1 1 2.6 7M3 5v6h5m4-4v5l3 2',
 tune:'M4 7h3m4 0h9M4 17h9m4 0h3M11 7a2 2 0 1 1-4 0 2 2 0 0 1 4 0m6 10a2 2 0 1 1-4 0 2 2 0 0 1 4 0',
 plus:'M12 4v16M4 12h16',book:'M12 6C8 3 4 4 2 5v14c3-1 7-1 10 1 3-2 7-2 10-1V5c-2-1-6-2-10 1v14',
 clipboard:'M9 5H6a2 2 0 0 0-2 2v12a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V7a2 2 0 0 0-2-2h-3M9 3h6v4H9zM8 12h8m-8 4h5',
 down:'M5 9l7 7 7-7',mic:'M9 6a3 3 0 0 1 6 0v6a3 3 0 0 1-6 0zM5 11a7 7 0 0 0 14 0M12 18v3m-3 0h6',
 clear:'M4 6h16M9 6V3h6v3M6 6l1 15h10l1-15m-8 4v7m4-7v7',bolt:'M14 2L4 14h7l-1 8 10-13h-7z',
 shine:'M10 4q1 8 8 9-7 1-8 9-1-8-8-9 7-1 8-9zm8-3v7m-3-3.5h6M19 17v4m-2-2h4',
 layers:'M2 8l10-5 10 5-10 5zM2 12l10 5 10-5M2 16l10 5 10-5',
 expand:'M9 4H4v5m11-5h5v5M4 15v5h5m11-5v5h-5',contract:'M4 9h5V4m6 0v5h5M4 15h5v5m6 0v-5h5',
 warning:'M12 3l10 18H2zM12 9v5m0 3v.3',x:'M5 5l14 14M19 5L5 19',
 window:'M3 5h18v14H3zM3 9h18M6 7h.5M9 7h.5',chart:'M3 3h18v14H3zM9 21l3-4 3 4M7 13v-2m5 2V7m5 6V9',
 film:'M2 5h20v14H2zM10 9l5 3-5 3zM5 5v14M19 5v14',download:'M12 3v12m-5-5 5 5 5-5M4 15v5h16v-5',
 copy:'M9 8h11v13H9zM5 16H3V3h11v2',lock:'M5 10h14v11H5zM8 10V7a4 4 0 0 1 8 0v3m-4 5v2',
 keyboard:'M2 5h20v14H2zM6 9h.1m4 0h.1m4 0h.1m4 0h.1M6 12h.1m4 0h.1m4 0h.1m4 0h.1M8 15h8',
 check:'M4 12l5 5L20 6',stop:'M5 5h14v14H5z'
};
function icon(node,name){
 const svg=document.createElementNS('http://www.w3.org/2000/svg','svg');
 for(const [key,val] of Object.entries({viewBox:'0 0 24 24',fill:'none',stroke:'currentColor','stroke-width':1.75,'stroke-linecap':'round','stroke-linejoin':'round','aria-hidden':true}))svg.setAttribute(key,val);
 const p=document.createElementNS(svg.namespaceURI,'path');p.setAttribute('d',paths[name]);svg.append(p);node.replaceChildren(svg);
}
$$('[data-icon]').forEach(n=>icon(n,n.dataset.icon));
const modes=['快速整理','专业优化','深度规划'];
const notes=['去掉口头重复，保留原本的意思和语气。','细化目标与效果，补充专业术语和验收标准。','先讨论方向和细节，等你确认后再生成完整提示词。'];
const examples=['摄影社团招新网页','实训室数据汇报','从模糊的比赛想法开始','耳机科普短片'];
const idea=$('#idea'),extra=$('#extra'),body=$('#body'),editor=$('#editing'),view=$('#view'),dialog=$('#modal');
const state={mode:1,page:'draft',entry:null,history:[],busy:false,ready:false,editing:false,raw:'',next:'',id:0,started:0,first:false,whole:false,lastTime:null,exported:null,prefs:{theme:'day',size:16}};
let tick=0,frame=0,toastTimer=0,lastDirty=false,oldIdea=null;
const send=(kind,payload={})=>{ if(native)native.postMessage({kind,...payload}); };
function el(tag,text,cls){const n=document.createElement(tag);if(text!==undefined)n.textContent=text;if(cls)n.className=cls;return n;}
function btn(text,fn,cls){const n=el('button',text,cls);n.type='button';n.onclick=fn;return n;}
const show=(s,on)=>$(s).hidden=!on;
const model=$('#model'),effort=$('#effort'),photos=$('#photos'),paper=$('.paper');
let catalog=[],pictures=[],pending=false,revision=0,lastRevision=0;
const defaults=['low','medium','xhigh'];
const effortName=s=>({low:'Low',medium:'Medium',high:'High',xhigh:'XHigh',max:'Max',ultra:'Ultra',persistent:'Persistent',minimal:'Minimal',none:'None'})[s]||s;
function activeModel(){return catalog.find(c=>c.model===model.value);}
function applyEffort(wanted=defaults[state.mode]){
 const c=activeModel();
 effort.replaceChildren();
 if(!c)return;
 for(const key of c.efforts)effort.add(new Option(effortName(key),key));
 effort.value=c.efforts.includes(wanted)?wanted:(c.efforts.includes(c.standard)?c.standard:c.efforts[0]);
 if(effort.value!==wanted)toast('当前模型不支持 '+effortName(wanted)+'，已选 '+effortName(effort.value)+'。');
}
function configure(models){
 let preferred=catalog.length?model.value:'',was=catalog.length?effort.value:'';
 if(!preferred)try{preferred=localStorage.getItem('lixu-model');}catch{}
 catalog=models;
 model.replaceChildren();
 for(const c of catalog)model.add(new Option(c.label||c.model,c.model));
 if(!catalog.length){model.add(new Option('请检测登录',''));refresh();return;}
 const found=catalog.find(c=>c.model===preferred);
 model.value=(found||catalog.find(c=>c.preferred)||catalog[0]).model;
 applyEffort(was&&found&&found.efforts.includes(was)?was:defaults[state.mode]);
 if(preferred&&!found)toast('上次的模型已不可用，请核对当前选择。');
 refresh();
}
model.onchange=()=>{
 const c=activeModel();
 if(!c)return;
 try{localStorage.setItem('lixu-model',c.model);}catch{}
 applyEffort(effort.value);refresh();
};
effort.onchange=refresh;
function redraw(){
 photos.replaceChildren();photos.hidden=!pictures.length;
 pictures.forEach((url,i)=>{
   const tile=el('div',undefined,'photo'),img=el('img');
   img.alt='图 '+(i+1);img.src=url;
   const preview=btn('',()=>{const n=modal('图 '+(i+1)+' / '+pictures.length);const full=img.cloneNode();full.className='zoom';n.append(full);},'thumb');
   preview.append(img,el('span',String(i+1)));
   const remove=btn('×',()=>{if(!state.busy&&!pending){pictures.splice(i,1);revision++;redraw();refresh();}},'remove');
   remove.setAttribute('aria-label','移除图 '+(i+1));tile.append(preview,remove);photos.append(tile);
 });
}
function wipePhotos(){pictures=[];revision++;lastRevision=revision;redraw();}
async function encodeImage(file){
 if(!['image/jpeg','image/png','image/webp'].includes(file.type))throw Error('支持 PNG、JPEG、WebP 图片。');
 if(file.size>20*1024*1024)throw Error('单张原图请控制在 20 MB 以内。');
 const img=await createImageBitmap(file);
 try{
  const scale=Math.min(1,2560/Math.max(img.width,img.height));
  const canvas=el('canvas');canvas.width=Math.max(1,Math.round(img.width*scale));canvas.height=Math.max(1,Math.round(img.height*scale));
  const ctx=canvas.getContext('2d');ctx.fillStyle='#fff';ctx.fillRect(0,0,canvas.width,canvas.height);ctx.drawImage(img,0,0,canvas.width,canvas.height);
  let url=file.type==='image/png'?canvas.toDataURL('image/png'):'';
  if(!url||url.length>2100000)url=canvas.toDataURL('image/jpeg',.94);
  if(url.length>3900000)url=canvas.toDataURL('image/jpeg',.84);
  if(!url.startsWith('data:image/'))throw Error('图片解码失败。');
  return url;
 }finally{img.close();}
}
async function attach(files){
 if(state.busy||pending||!files.length)return;
 if(demo){toast('图片理解请使用桌面版，网页仅回放示例。');return;}
 if(pictures.length+files.length>4){toast('最多添加 4 张图片。');return;}
 pending=true;refresh();
 try{
  const next=[...pictures];
  for(const f of files)next.push(await encodeImage(f));
  if(next.reduce((n,s)=>n+s.length,0)>9000000)throw Error('图片总量过大，请分批添加或缩小图片。');
  pictures=next;revision++;redraw();
  if(!extra.value.trim()&&innerWidth>930)$('#extraBox').open=false;
  idea.focus();
  toast('已添加图片，将随本轮请求发送给 Codex。');
 }catch(e){toast(e instanceof DOMException?'图片无法解码，请重新截图或换一张图片。':e.message);}
 finally{pending=false;refresh();}
}
$('#attach').onclick=()=>{if(demo)toast('图片理解请使用桌面版。');else $('#files').click();};
$('#files').onchange=e=>{const files=[...e.target.files];e.target.value='';attach(files);};
document.addEventListener('paste',e=>{
 if(dialog.open||e.target===editor||e.target===chat||state.busy)return;
 const files=[...e.clipboardData.files].filter(f=>f.type.startsWith('image/'));
 if(files.length){e.preventDefault();attach(files);}
});
document.addEventListener('dragover',e=>{if(e.dataTransfer.types.includes('Files')){e.preventDefault();paper.classList.add('over');}});
document.addEventListener('dragleave',e=>{if(!e.relatedTarget)paper.classList.remove('over');});
document.addEventListener('drop',e=>{e.preventDefault();paper.classList.remove('over');if(!dialog.open)attach([...e.dataTransfer.files]);});
function updateControls(){
 const c=activeModel();
 model.disabled=effort.disabled=demo||state.busy||!c;
 $('#attach').disabled=pending||state.busy||pictures.length>=4;
 for(const b of $$('.remove'))b.disabled=pending||state.busy;
 $('#run').disabled=pending||(!state.busy&&!c);
 if(pending)$('#cta').textContent='正在处理图片';
 if(!state.busy&&pictures.length)$('#privacy').textContent='图片随本轮提交，历史只保存文字和图片数量';
 else if(native)$('#privacy').textContent='优化、讨论与修订时向 Codex 提交内容，历史记录在本机加密保存';
 if(!state.busy&&pictures.length&&c&&!c.vision)$('#modeDesc').textContent='该模型不支持图片，请换用可读图的模型。';
 else if(!state.busy&&pictures.length&&!state.entry)$('#meta').textContent='已添加 '+pictures.length+' 张参考图';
 if(!state.busy&&state.entry?.model&&!state.lastTime)$('#meta').title=state.entry.model+' · '+effortName(state.entry.effort)+' · '+state.entry.imageCount+' 张图';
}
function toast(msg){clearTimeout(toastTimer);$('#toast').textContent=msg;show('#toast',true);toastTimer=setTimeout(()=>show('#toast',false),3000);}
function problem(msg,retry=true){$('#problem').textContent=msg;show('#retry',retry);show('#notice',true);}
function modal(title){$('#modalTitle').textContent=title;const nodes=$('#dialogBody');nodes.replaceChildren();if(!dialog.open)dialog.showModal();return nodes;}
function close(){dialog.close();}
function ask(text,go,label='继续'){
 const n=modal('请确认');n.append(el('p',text,'hint'));const a=el('div',undefined,'choices');
 a.append(btn('取消',close,'outline'),btn(label,()=>{close();go();},'primary'));n.append(a);
}
function inputs(){return {idea:idea.value,extra:extra.value,mode:state.mode,model:model.value,effort:effort.value,images:[...pictures]};}
function changed(){const a=state.entry;return !a||idea.value!==a.idea||extra.value!==a.extra||state.mode!==a.mode||revision!==lastRevision||!!(a.model&&(a.model!==model.value||a.effort!==effort.value));}
function dirty(){return !!plan||talk.picks.size>0||!!chat.value.trim()||(state.entry?changed()||(editor.value!==state.entry.result.prompt&&editor.value!==state.exported):!!(idea.value.trim()||extra.value.trim()||pictures.length));}
function replace(go){ if(state.busy||pending)return; if(dirty())ask('当前有尚未保存的输入或修改。要替换这些内容吗？',go,'替换');else{close();go();} }
function replayIndex(input){
 const prior=state.entry;
 if(prior&&prior.idea===input.idea&&(prior.extra!==input.extra||editor.value!==prior.result.prompt))return -1;
 return window.samples.findIndex(e=>e.result&&e.idea===input.idea&&e.mode===input.mode&&e.extra===input.extra);
}
async function carryTask(input){
 const text=['模式：'+modes[input.mode],'想法：'+input.idea,input.extra&&'补充：'+input.extra,input.previous&&'上次稿件：'+input.previous].filter(Boolean).join('\n\n');
 try{
   await navigator.clipboard.writeText(text);
   toast('已复制本地任务。请粘贴到桌面版，未在线生成。');
 }catch{
   const n=modal('请手动复制到桌面版');
   const box=el('textarea');box.value=text;box.readOnly=true;box.setAttribute('aria-label','本地任务');
   n.append(box);box.select();
 }
}
function refresh(){
 if(oldIdea!==idea.value){oldIdea=idea.value;$('#count').textContent=Array.from(oldIdea).length.toLocaleString('zh-CN')+' 字';}
 show('#erase',!!idea.value&&!state.busy);
 $('#modeDesc').textContent=notes[state.mode];
 $$('[data-mode]').forEach(b=>b.setAttribute('aria-pressed',+b.dataset.mode===state.mode));
 const prior=state.entry,same=prior&&prior.idea===idea.value;
 const label=same&&(chat.value.trim()||talk.picks.size)&&prior.extra===extra.value&&revision===lastRevision?
   (state.page==='options'&&talk.picks.size?'预览所选修订':state.page==='options'?'继续填写问题':'返回方向讨论'):!same?'开始优化':!changed()&&prior.result.prompt===editor.value?'再优化一次':'继续优化';
 const canReplay=demo&&replayIndex(inputs())>=0;
 const deep=state.mode===2;
 const returning=deep&&sameMaterials()&&prior?.mode===2&&!!editor.value.trim();
 $('#cta').textContent=state.busy?(task?'停止本轮':demo?'停止回放':'停止优化'):demo?
   !idea.value.trim()?'先输入想法':canReplay?'回放样例':'复制本地任务':label;
 planningView();
 if(!state.busy&&deep){
   if(plan){
     $('#cta').textContent=!sameMaterials()?'更新需求讨论':'补充一条要求';
     $('#modeDesc').textContent=!sameMaterials()?'材料已变更，请重新梳理后再确认。':'可直接补充确定的要求，或在讨论区继续追问。';
     $('#reviewPlan').disabled=pending||!sameMaterials()||!activeModel();
   }else if(returning)$('#cta').textContent=state.page==='options'&&talk.picks.size?'预览所选修订':'继续讨论';
   else if(native||canReplay)$('#cta').textContent=demo?'体验需求讨论':'开始需求讨论';
 }
 if(demo&&!state.busy&&idea.value.trim()&&!canReplay&&!plan){
   $('#modeDesc').textContent='复制后到桌面版使用。在线仅回放样例。';
 }
 $('#shortcut').textContent=state.busy?'Esc':'Ctrl ↵';
 const copyText=state.busy?state.raw:editor.value;
 $('#copy').disabled=!copyText.trim()||(state.busy&&!state.whole);
 $('#export').disabled=!editor.value.trim()||state.busy;
 $('#meta').textContent=state.busy?(state.whole?'正文可复制':state.raw.length?'正在撰写 · '+state.raw.length+' 字':'正在生成'):
  prior?(changed()?'当前显示上一稿':!editor.value?'等待补充':Array.from(editor.value).length+' 字 · '+(editor.value!==prior.result.prompt?'已编辑':state.lastTime?state.lastTime.toFixed(1)+' 秒':modes[state.mode])):(idea.value.trim()?'准备就绪':'等待输入');
 updateControls();
 if(!state.busy&&lastDirty!==dirty()){lastDirty=!lastDirty;send('dirty',{dirty:lastDirty});}
}
function setInputs(e){idea.value=e.idea||'';extra.value=e.extra||'';state.mode=e.mode??1;wipePhotos();
 if(catalog.some(c=>c.model===e.model))model.value=e.model;
 applyEffort(e.effort||defaults[state.mode]);
 if(e.extra)$('#extraBox').open=true;}
function reset(e={}){clearPlan();startTalk();draftPosition=0;state.entry=null;state.lastTime=null;state.exported=null;state.raw='';state.editing=false;editor.value='';setInputs(e);show('#notice',false);show('#badge',false);$('#meta').title='';$('#extra').placeholder='受众、交付形式、参考风格，或不希望出现的内容';setPage('draft');refresh();idea.focus();idea.setSelectionRange(idea.value.length,idea.value.length);}
let draftPosition=0;
function heading(line){
 const s=line.trim();
 if(/^#{1,6}\s+\S/.test(s))return true;
 if(!s||s.length>32||/[。？！；，,!?]/.test(s))return false;
 return /^(?:[一二三四五六七八九十]+[、.．]|第.{1,5}(?:阶段|部分|步)|【.+】$)/.test(s)||
   (s.length<=18&&!/[：:、]/.test(s)&&!/^[-•*]\s/.test(s));
}
function paintText(text){
 const fragment=document.createDocumentFragment();
 const lines=text.split('\n');
 let gap=false;
 const clean=s=>s.trim().replace(/^#{1,6}\s+/,'').replace(/^\*\*(.+)\*\*$/,'$1');
 const title=$('#title');
 const sameTitle=!!lines[0]?.trim()&&clean(lines[0])===clean(title.textContent)&&lines.slice(1).some(s=>s.trim());
 lines.forEach((line,i)=>{
   if(!line.trim()){gap=true;return;}
   if(sameTitle&&i===0)return;
   const list=line.match(/^\s*(\d{1,3}(?:[.．](?!\d)|[、)）])\s*|[-•*]\s+)(.+)$/);
   const numbered=list&&/^\d/.test(list[1])&&line.length<26&&!/[。？，；：!?]/.test(line)&&
     (!i||gap)&&lines[i+1]?.trim()&&!/^\s*\d+[.．、)）]/.test(lines[i+1]);
   const isHeading=numbered||(!list&&heading(line)&&(gap||!i||/^(?:#|【|第|[一二三四五六七八九十]+、)/.test(line.trim())));
   const node=el(isHeading?'h3':'p',isHeading?clean(line):line);
   if(list&&!isHeading){
     node.className='item';
     node.replaceChildren(el('span',list[1].trim(),'marker'),el('span',list[2]));
   }
   if(gap)node.classList.add('break');
   fragment.append(node);gap=false;
 });
 body.replaceChildren(fragment);
}
function comparison(n,d){
 if(!d.prompt)return;
 const group=el('details',undefined,'comparison');
 group.append(el('summary','逐段对照'));
 const source=[state.entry.idea,state.entry.extra,state.entry.imageCount?state.entry.imageCount+' 张参考图':''].filter(Boolean).join('\n');
 if(source)group.append(el('strong','原始要求'),el('p',source,'sourceText'));
 const lines=d.prompt.split(/\n+/).map(s=>s.trim()).filter(Boolean);
 const controls=el('div',undefined,'compareNav'),picker=el('select'),part=el('p',undefined,'excerpt');
 picker.setAttribute('aria-label','查看生成稿段落');
 lines.forEach((s,i)=>picker.add(new Option('第 '+(i+1)+' 段 / '+lines.length,String(i))));
 const prev=btn('上一段',()=>move(picker.selectedIndex-1)),next=btn('下一段',()=>move(picker.selectedIndex+1));
 const hint=el('p','','hint');
 function move(i){
   picker.selectedIndex=i;prev.disabled=i===0;next.disabled=i===lines.length-1;
   part.textContent=lines[i];
   const terms=new Set(lines[i].match(/[\u4e00-\u9fa5]{2}|[a-z0-9]{3,}/gi)||[]);
   const ids=(d.changes||[]).flatMap((c,j)=>[...terms].some(t=>c.includes(t))?[j+1]:[]);
   hint.textContent=ids.length?'与下方第 '+ids.join('、')+' 条改动有共同关键词。':'本段没有直接匹配的改动说明。';
 }
 picker.onchange=()=>move(picker.selectedIndex);
 controls.append(picker,prev,next);
 group.append(el('strong','生成时的优化稿'),controls,part,hint);
 move(0);n.append(group);
}
function setPage(which){
 if(task||(state.busy&&which!=='draft')||(plan&&!plan.generating&&which!=='options'))return;
 if(state.page==='draft'&&which==='draft'&&!state.busy&&state.entry)draftPosition=view.scrollTop;
 if(state.page==='draft'&&which!=='draft'&&state.entry)draftPosition=view.scrollTop;
 state.page=which;
 if(which!=='terms')$('#more').replaceChildren();
 $$('[data-page]').forEach(b=>{const active=b.dataset.page===which;b.setAttribute('aria-selected',active);b.tabIndex=active?0:-1;});
 const d=state.entry?.result;
 const isDraft=which==='draft';
 const discussing=which==='options'&&!!d;
 show('#composer',discussing);show('.resultBase',!discussing);
 const empty=state.busy?!state.raw:!d||(isDraft&&!d.prompt);
 show('#empty',empty);show('#article',!empty&&isDraft);show('#more',!empty&&!isDraft);show('#exampleStrip',!d&&!state.busy&&isDraft);
 if(empty){
   const words=state.busy?(plan?.generating?['正在生成完整提示词','已确认的要求会融入正文、执行步骤与验收标准。']:['正在整理想法','正文生成后会逐段显示，可以随时停止。']):d?['还差一个关键选择','打开「方向讨论」，回答后预览修订。']:{
     draft:['让想法逐渐清晰','写下你的想法，或从下方挑一个示例。'],
     terms:['读懂专业表达','这里会解释哪些地方做了调整，以及术语的实际作用。'],
     plan:['把任务分成可检查的步骤','选择「深度规划」，生成后在这里查看执行顺序。'],
     options:['探索不同方向','生成后可以一起讨论尚未决定的细节。']
   }[which];
   $('#emptyTitle').textContent=words[0];$('#emptyCopy').textContent=words[1];
 }else if(!isDraft)details(d);
 else{
   $('#title').textContent=state.busy?'优化稿':d.title;
   show('#edit',!state.busy);show('#editing',state.editing);show('#body',!state.editing);
   if(!state.busy&&!state.editing)paintText(editor.value);
 }
 view.scrollTop=isDraft&&!empty&&!state.busy?draftPosition:0;
 if(!state.busy)refresh();
}
function details(d){
 const n=$('#more');n.replaceChildren();
 const head=(s,txt)=>n.append(el('h2',s),el('p',txt,'hint'));
 const line=(s)=>n.append(el('p',s,'note'));
 if(state.page==='terms'){
   head('优化解读','对照本次原话，看看怎样把模糊想法落到具体要求。');
   comparison(n,d);
   (d.changes||[]).forEach((change,i)=>{
     const item=el('p',undefined,'change');item.append(el('b',String(i+1)),el('span',change));n.append(item);
   });
   if(d.terms.length)n.append(el('h3','术语与实际效果','sectionTitle'));
   for(const t of d.terms){const a=el('div',undefined,'term');a.append(el('strong',t.term),el('p',t.meaning),el('p',t.use));n.append(a);}
   if(!d.terms.length&&!d.changes?.length)line('这一稿没有需要额外解释的术语。');
 }else if(state.page==='plan'){
   head('执行计划',d.steps.length?'按执行顺序查看各阶段需要做的事。':'本稿无需拆分。大型任务可以切换到「深度规划」。');
   d.steps.forEach((s,i)=>{const p=el('div',undefined,'step');p.append(el('b',String(i+1).padStart(2,'0')),el('span',s));n.append(p);});
 }else{
   renderDiscussion(n);
 }
}

// Deep planning has its own contract. A successful interview never creates a draft.
let plan=null;
function clearPlan(){
 if(plan)send('endPlan',{planId:plan.id});
 plan=null;
}
function sameMaterials(){
 return state.entry?.idea===idea.value&&state.entry.extra===extra.value&&revision===lastRevision;
}
function planningView(){
 const interviewing=task?.operation==='interview';
 const waiting=interviewing&&!task.continuing;
 const stage=plan?.generating?3:plan||interviewing?1:0;
 show('#planSteps',!!stage);show('.tabs',!stage);
 if(stage)markStep(stage);
 if(waiting){
   show('#composer',false);show('.resultBase',false);
   show('#more',false);show('#article',false);show('#empty',true);show('#exampleStrip',false);
   $('#emptyTitle').textContent='正在梳理你的项目';
   $('#emptyCopy').textContent='先核对目标和关键取舍，确认后才会生成完整提示词。';
 }
}
function markStep(step){
 $$('#planSteps span').forEach((s,i)=>{
   s.classList.toggle('complete',i+1<step);
   if(i+1===step)s.setAttribute('aria-current','step');else s.removeAttribute('aria-current');
 });
}
function interview(input,continuing=false,example=-1){
 if(state.busy||pending)return;
 const user=continuing?chat.value.trim():'';
 const current=continuing?topics().find(q=>q.ask===talk.current):null;
 const context=continuing?{
   已核对中的摘要:plan.outline,已选答案:chosen(),近期对话:talk.turns.slice(-8),
   当前问题:user?current:undefined,其他待讨论:topics().filter(q=>!talk.picks.has(q.ask)).map(q=>q.ask),
   最新发言:user||'请沿着已选方向核查还有什么会明显影响成果。已清楚的不用再问。'
 }:{首次讨论:true};
 const payload={...input,operation:'interview',conversation:JSON.stringify(context)};
 if(continuing)Object.assign(payload,{planId:plan.id,previous:plan.previous,skipped:[...talk.skipped],decisions:talk.confirmed});
 forgetProposal();
 task={operation:'interview',continuing,user,topic:current?.ask,previous:payload.previous||'',example};
 state.id++;state.started=performance.now();state.raw=state.next='';state.whole=false;
 busy(true);$('#more').inert=composer.inert=$('#draftTab').disabled=true;
 $('#stage').textContent=continuing?'正在结合你的回答核对细节':'正在理解目标和使用场景';
 if(innerWidth<=930||innerHeight<600)$('#result').scrollIntoView({block:'start'});
 if(native)send('generate',{id:state.id,...payload});
 else{
   const id=state.id,entry=structuredClone(window.samples[example]);
   const {understanding,questions}=entry.result;
   entry.result={title:'需求讨论',prompt:'',terms:[],changes:[],steps:[],understanding,questions,
     points:['对比两个学期的实训室设备利用率，面向学院老师。','报告限 5 分钟、8 页以内。只用原始表格，不联网，不编数据，不写演讲稿。'],
     reply:'时间有限，首个案例会影响老师最先关注的问题。'};
   setTimeout(()=>receive({kind:'interview',entry,id}),180);
 }
}
function receiveInterview(m){
 const job=task;
 task=null;
 $('#more').inert=composer.inert=$('#draftTab').disabled=false;
 if(m.kind==='failed'){
   busy(false);setPage(state.page);badge();
   if(m.text)problem(m.text,false);else toast('已停止，之前的内容已保留。');
   return;
 }
 const e=m.entry,r=e.result;
 if(!job?.continuing&&!plan?.generating){
   startTalk(e);
   plan={previous:job.previous,example:job.example};
   lastRevision=revision;state.exported=null;state.lastTime=null;
   state.editing=false;editor.value='';body.replaceChildren();draftPosition=0;
   editing(false);
 }
 chat.value='';
 const conflict=plan.generating;
 plan.id=m.id;plan.generating=false;
 state.entry=e;
 e.idea=e.idea.replace(/\r\n/g,'\n');e.extra=(e.extra||'').replace(/\r\n/g,'\n');
 if(!conflict){
   plan.outline=[r.understanding,...(r.points||[])].filter(Boolean).join('\n');
   talk.goal=r.understanding;
   plan.points=r.points||[];
   if(demo)plan.sampleOutline=plan.outline;
   plan.intro=r.reply;
 }else{
   state.raw=state.next='';body.replaceChildren();
 }
 talk.questions=r.questions;talk.current='';
 if(job?.continuing||conflict)talk.turns.push({user:job?.user||'',topic:job?.topic,
   reply:conflict?'还有一处要求需要先确认。补充后请再次核对需求。':r.reply,
   followups:r.questions.map(q=>q.ask)});
 busy(false);setPage('options');view.scrollTop=0;
}
function reviewPlan(){
 if(!plan||state.busy||pending)return;
 if(!sameMaterials())return problem('原始材料已变化，请先更新讨论。',false);
 if(chat.value.trim()){chat.focus();toast('还有未发送的内容，请先发送或清空。');return;}
 const n=modal('核对需求');dialog.scrollTop=0;markStep(2);
 const panel=el('div',undefined,'planReview');
 const source=fold('原始材料'+(pictures.length?' · '+pictures.length+' 张图':''));
 source.append(el('p',[idea.value,extra.value].filter(Boolean).join('\n'),'answer'));
 if(plan.previous)source.append(el('strong','参考原稿'),el('p',plan.previous,'answer'));
 if(talk.confirmed.length)source.append(el('p',talk.confirmed.join('\n'),'answer'));
 const label=el('label','目标与项目细节');label.htmlFor='briefText';
 const brief=el('textarea');brief.id='briefText';brief.value=plan.outline;brief.rows=Math.min(12,Math.max(5,plan.outline.split('\n').length+2));
 panel.append(el('p',demo?'静态演示将回放示例正文和所选内容。':'请直接修改理解有误或遗漏的内容。确认后会结合原始材料成稿，以你的更正为准。','hint'),source,label,brief);
 if(talk.picks.size){
   panel.append(el('strong','我选择的要求 · '+talk.picks.size));
   for(const item of chosen()){
     const row=el('div',undefined,'reviewChoice');
     row.append(el('span',item.ask),el('p',item.requirement));panel.append(row);
   }
 }
 const open=topics().filter(q=>!talk.picks.has(q.ask));
 if(open.length){
   const remaining=fold(open.length+' 个未选问题 · 不会代选');
   open.forEach(q=>remaining.append(el('p',q.ask,'note')));panel.append(remaining);
 }
 const actions=el('div',undefined,'actions reviewBar');
 const generate=btn(demo?'确认并回放样例':'确认并生成完整提示词',()=>{
   if(!brief.value.trim()||!sameMaterials()||state.busy||pending)return;
   const decisions=[...talk.confirmed,brief.value.trim(),...chosen().map(p=>p.ask+' → '+p.requirement)];
   const payload={...inputs(),planId:plan.id,confirmed:true,operation:'finalize',
     previous:plan.previous,decisions:[...new Set(decisions)],skipped:[...talk.skipped]};
   plan.generating=true;
   close();beginDraft(payload,plan.example);
 },'primary');
 generate.id='confirmPlan';
 generate.disabled=!brief.value.trim();
 brief.oninput=()=>{plan.outline=brief.value;generate.disabled=!brief.value.trim();};
 actions.append(btn('继续讨论',close,'outline'),generate);
 n.append(panel,actions);
}
dialog.addEventListener('close',()=>{
 if(plan&&!state.busy&&!dialog.open&&$('#briefText')){
   const [goal,...points]=plan.outline.split('\n').filter(s=>s.trim());
   talk.goal=goal||'';plan.points=points;markStep(1);drawTalk();
 }
});
function abandonDiscussion(){
 clearPlan();startTalk();state.entry=null;draftPosition=0;editor.value='';state.editing=false;
 show('#badge',false);show('#notice',false);setPage('draft');
}
function switchMode(mode){
 if(mode===state.mode||state.busy)return;
 const change=()=>{if(plan)abandonDiscussion();state.mode=mode;applyEffort();refresh();};
 if(plan)ask('切换模式会结束这次尚未成稿的讨论，原始文字和图片会保留。',change,'切换模式');
 else change();
}
function continuePlan(){
 if(!sameMaterials()){
   ask('原始材料已变化。要基于新材料重新讨论吗？这会清空本轮暂选和问答。',()=>{
     abandonDiscussion();submit();
   },'重新讨论');return;
 }
 if(!activeModel()||pending)return;
 if(pictures.length&&!activeModel().vision)return problem('请切换到支持图片的模型。',false);
 if(demo){reviewPlan();return;}
 interview(inputs(),true);
}

let talk=null,task=null;
const chat=$('#chat'), composer=$('#composer');
function forgetProposal(){
 if(talk?.cache){send('discard',{id:talk.cache.id});talk.cache=null;}
}
function startTalk(e){
 forgetProposal();
 clearTimeout(toastTimer);show('#toast',false);
 chat.value='';
 talk={questions:e?.result.questions||[],goal:e?.result.understanding||'',turns:[],
   picks:new Map(),skipped:new Set(e?.skipped||[]),confirmed:e?.decisions||[],current:'',serial:0,preview:null};
}
const compact=s=>(s||'').normalize('NFKC').toLowerCase().replace(/^(?:建议|可以|优先|请|希望|应当|需要|采用|支持)+/,'').replace(/[^\p{L}\p{N}]/gu,'');
const pairs=s=>new Set(Array.from({length:s.length-1},(_,i)=>s.slice(i,i+2)));
function covered(s,material,grams){
 const key=compact(s);
 if(key.length<5)return false;
 if(material.includes(key))return true;
 if(key.length<10)return false;
 const words=[...pairs(key)];
 return words.filter(w=>grams.has(w)).length>=words.length*.86;
}
function knownText(){return compact([idea.value,extra.value,editor.value,...talk.confirmed].join(' '));}
function topics(){
 const text=knownText(),grams=pairs(text),seen=new Set(),out=[],knownDecisions=compact(talk.confirmed.join(' '));
 for(const q of talk.questions){
   const key=compact(q.ask);
   if(!key||seen.has(key)||talk.skipped.has(q.ask))continue;
   seen.add(key);
   const options=q.options?.length?q.options:(q.choices||[]).map(label=>({label,requirement:label,impact:''}));
   // A full option already present usually means the decision was made. Do not silently pick the alternative.
   if(!talk.picks.has(q.ask)&&((key.length>=5&&knownDecisions.includes(key))||options.some(o=>covered(o.requirement,text,grams))||
     out.some(old=>compact(old.ask).length>=10&&covered(q.ask,compact(old.ask),pairs(compact(old.ask))))))continue;
   const unique=options.filter((o,i)=>options.findIndex(v=>compact(v.requirement)===compact(o.requirement))===i);
   out.push({...q,options:unique,best:options[q.recommended-1]});
 }
 return out;
}
function badge(list=topics()){
 const count=list.filter(q=>!talk.picks.has(q.ask)).length;
 show('#badge',count>0&&!state.busy);$('#badge').textContent=count;
}
function chosen(){return [...talk.picks.values()];}
function drawTalk(top=false){
 const pos=view.scrollTop;
 renderDiscussion($('#more'));view.scrollTop=top?0:pos;refresh();
}
function choose(q,o){
 const prior=talk.picks.get(q.ask);
 if(!o||prior?.requirement===o.requirement)talk.picks.delete(q.ask);
 else talk.picks.set(q.ask,{ask:q.ask,requirement:o.requirement,label:o.label});
 drawTalk();
}
function writeAnswer(q){
 const n=modal(q?'写下你的选择':plan?'补充一条要求':'新增一条决定');
 const old=q&&talk.picks.get(q.ask);
 n.append(el('p',q?.ask||'写下你已确定的具体要求。','hint'));
 const box=el('textarea');box.rows=4;box.maxLength=3000;box.value=old?.requirement||'';
 box.placeholder='用你自己的话说就好';box.id='customText';box.setAttribute('aria-label','我的决定');
 const actions=el('div',undefined,'actions end');
 const save=btn(plan?'加入需求清单':'加入待修订',()=>{
   const value=box.value.trim();
   if(!value)return;
   const text=knownText();
   if(covered(value,text,pairs(text))||chosen().some(x=>x.ask!==q?.ask&&compact(x.requirement)===compact(value))){
     tip.textContent='这条要求已经写过了。请补充不同的细节。';box.focus();return;
   }
   const key=q?.ask||'补充决定 '+(++talk.serial);
   talk.picks.set(key,{ask:key,label:'我的选择',requirement:value});
   close();drawTalk();
 },'primary');
 save.id='setAnswer';
 const tip=el('p',plan?'核对时会列出你的选择，确认后才会生成正文。':'暂存后仍可修改，确认修订前原稿保持不变。','hint');
 actions.append(btn('取消',close,'outline'),save);n.append(box,tip,actions);box.focus();
}
function fold(title){
 const group=el('details',undefined,'fold'),summary=el('summary',title);
 group.append(summary);return group;
}
function displayTurn(n,t){
 if(t.topic&&n.tagName==='DETAILS')n.append(el('p',t.topic,'hint'));
 if(t.user)n.append(el('p',t.user,'asked'));
 if(t.reply){
   const parts=t.reply.split(/\n\s*\n/);
   if(t===talk.turns.at(-1)&&t.reply.length>180&&parts.length>1){
     n.append(el('p',parts.shift(),'answer'));
     const detail=fold('展开详细分析');detail.append(el('p',parts.join('\n\n'),'answer'));n.append(detail);
   }else n.append(el('p',t.reply,'answer'));
 }
}
function renderDiscussion(n){
 n.replaceChildren();
 const list=topics(),index=Math.max(0,list.findIndex(q=>q.ask===talk.current)),q=list[index];
 talk.current=q?.ask||'';badge(list);
 const last=talk.afterRevision?null:talk.turns.at(-1);
 const earlier=last?talk.turns.slice(0,-1):talk.turns;
 if(earlier.length){
   const past=fold('之前的讨论 · '+earlier.length+' 轮');
   for(const turn of earlier)displayTurn(past,turn);
   n.append(past);
 }
 if(last){
   displayTurn(n,last);
 }else if(talk.goal){
   const goal=el('div',undefined,'goal');
   goal.append(el('strong','我理解的目标'),el('span',talk.goal));n.append(goal);
 }
 if(plan){
   if(!last&&plan.intro&&(!q||!q.gap))n.append(el('p',plan.intro,'answer'));
   if(plan.points.length||last){
     const recap=fold('已梳理的需求'+(plan.points.length?' · '+plan.points.length+' 项':''));
     if(last&&talk.goal)recap.append(el('p',talk.goal,'answer'));
     plan.points.forEach(p=>recap.append(el('p',p,'note')));n.append(recap);
   }
 }
 if(q){
   const nav=el('div',undefined,'topicNav');
   nav.append(el('strong',talk.picks.has(q.ask)?'已暂选':last?.followups?.includes(q.ask)?'接着讨论':'待讨论'),el('span',(index+1)+' / '+list.length));
   function move(i){talk.current=list[i].ask;drawTalk(true);}
   const prev=btn('上一题',()=>move(index-1)),next=btn('下一题',()=>move(index+1));
   prev.disabled=index===0;next.disabled=index===list.length-1;
   if(list.length>1)nav.append(prev,next);
   const skip=btn('跳过',()=>{
     talk.skipped.add(q.ask);talk.picks.delete(q.ask);talk.current=(list[index+1]||list[index-1])?.ask||'';drawTalk(true);
   },'skipTopic');
   nav.append(skip);
   const section=el('section',undefined,'topic');section.append(nav,el('h2',q.ask));
   if(q.gap)section.append(el('p',q.gap,'reason'));
   const active=talk.picks.get(q.ask);
   for(const o of q.options){
     const option=btn('',()=>choose(q,o),'route'),name=el('strong',o.label);
     option.setAttribute('aria-pressed',active?.requirement===o.requirement);
     if(o===q.best)name.append(el('small','推荐'));
     option.append(name);
     if(o.impact)option.append(el('span',o.impact));
     option.title=o.requirement;section.append(option);
   }

   const row=el('div',undefined,'actions topicActions');
   row.append(btn(active?'修改选择':'自己回答',()=>writeAnswer(q),'custom'));
   if(active)row.append(btn('撤回',()=>choose(q,null)));
   if(native)row.append(btn('就这题追问',()=>{chat.focus();chat.placeholder='这几个方案对我的项目分别有什么影响？';},'probe'));
   section.append(row);n.append(section);
 }else if(plan){
   n.append(el('h2','可以核对需求了'),el('p','还有顾虑就接着聊。核对时也能直接修改目标和细节。','hint'));
 }else if(!last||!last.reply){
   n.append(el('h2',talk.skipped.size?'暂无其他议题':'暂时没有待确认的问题'),
     el('p',native?'可以让理序再检查一遍当前稿，或直接说说你担心的场景。':'桌面版支持结合当前稿继续追问。','hint'));
 }
 const actions=el('div',undefined,'talkLinks');
 const add=btn('＋ 补充决定',()=>writeAnswer());if(plan)add.className='addPlanItem';actions.append(add);
 if(talk.skipped.size){
   actions.append(btn('已跳过 '+talk.skipped.size,()=>{
     const panel=modal('恢复议题');
     for(const ask of talk.skipped)recent(panel,ask,'点击恢复',()=>{
       talk.skipped.delete(ask);
       if(!talk.questions.some(x=>x.ask===ask))talk.questions.unshift({ask,options:[]});
       talk.current=ask;close();drawTalk(true);
     });
   }));
 }
 if(talk.confirmed.length)actions.append(btn('已采用 '+talk.confirmed.length,()=>{
   const panel=modal('此前采用的决定');
   talk.confirmed.forEach(t=>panel.append(el('p',t,'note')));
 }));
 n.append(actions);
 if(talk.picks.size){
   const group=fold((plan?'已选要求 · ':'待修订 · ')+talk.picks.size+' 项');group.open=true;
   for(const item of chosen()){
     const row=el('div',undefined,'pendingRow');
     row.append(el('span',item.requirement),btn('修改',()=>writeAnswer(item)),btn('移除',()=>choose(item,null)));
     group.append(row);
   }
   n.append(group);
 }
 syncComposer();
}
function syncComposer(){
 const count=talk.picks.size;
 show('#reviewPlan',!!plan);show('#preview',!plan);
 $('#chatHint').textContent=demo?'静态样例仅演示选择与确认，完整讨论请使用桌面版。':
    plan?'发送或继续讨论会使用 Codex 额度。核对需求后由你确认生成。':'讨论不会改稿。发送、检查遗漏或生成预览均使用 Codex 额度。';
 if(plan){
   $('#discuss').textContent=chat.value.trim()?'发送':'继续讨论';
   $('#discuss').title='结合你的选择继续讨论，暂不生成正文';
   chat.placeholder='直接回答、纠正理解，或告诉我你还在犹豫什么…';
   return;
 }
 $('#discuss').title='结合原稿和之前的对话讨论，使用一次 Codex 请求';
 $('#preview').textContent='预览修订'+(count?' · '+count:'');
 $('#preview').disabled=!count;
 $('#discuss').textContent=chat.value.trim()?'发送':'检查遗漏';
 chat.placeholder=talk.current?'对当前问题有疑问？在这里追问…':'告诉我你的顾虑或实际使用场景…';
}
function requestTalk(operation){
 if(state.busy||pending||!state.entry)return;
 if(plan){if(operation==='discuss')continuePlan();return;}
 const revise=operation==='revise',base=state.entry;
 if(!activeModel())return problem('请先检测 Codex 连接。',false);
 if(base.idea!==idea.value||base.extra!==extra.value||revision!==lastRevision){
   return problem('左侧材料已变更。请先按左侧要求重新优化，或恢复原材料再讨论本稿。',false);
 }
 const input=inputs(),current=topics().find(q=>q.ask===talk.current);
 if(revise&&!talk.picks.size)return;
 if(!editor.value.trim()&&!input.idea.trim()&&!pictures.length)return problem('请先重新添加本轮参考图。',false);
 if(pictures.length&&!activeModel().vision)return problem('请选择支持图片的模型。',false);
 if(revise&&chosen().some(x=>{const text=compact(editor.value);return covered(x.requirement,text,pairs(text));})){
   return problem('有选项已写入当前稿，请移除重复的待修订项。',false);
 }
 if(demo){
   if(revise){
     const result={...base.result,changes:['样例仅展示选择如何写入，桌面版会结合原文修订。'],questions:[],
       prompt:editor.value+'\n\n补充要求\n'+chosen().map(x=>x.requirement).join('\n')};
     preview({...base,result,decisions:[...talk.confirmed,...chosen().map(x=>x.requirement)]});
   }
   return;
 }
 const cacheKey=JSON.stringify([input.mode,input.model,input.effort,revision,editor.value,chosen(),[...talk.skipped]]);
 if(revise&&talk.cache?.id===state.id&&talk.cache.key===cacheKey){
   preview(talk.cache.entry);return;
 }
 forgetProposal();
 const user=chat.value.trim()||'请从实际使用和验收角度检查还有哪些重要遗漏，避开已讨论过的题目。';
 task={operation,user,cacheKey,topic:chat.value.trim()?current?.ask:'',start:performance.now()};
 const payload={...input,operation,previous:editor.value,decisions:talk.confirmed,skipped:[...talk.skipped]};
 if(revise)payload.pending=chosen().map(x=>x.ask+' → '+x.requirement);
 else payload.conversation=JSON.stringify({
   近期对话:talk.turns.slice(-8),已有议题:talk.questions.map(q=>q.ask),暂选:chosen(),
   当前追问针对:task.topic?current:undefined,最新提问:user
 });
 state.started=task.start;state.id++;state.whole=false;state.raw='';
 busy(true);$('#more').inert=composer.inert=$('#draftTab').disabled=true;
 $('#stage').textContent=revise?'正在对照原稿整合所选要求':'正在核对当前稿和你的问题';
 send('generate',{id:state.id,...payload});
}
function talkResult(m){
 const job=task;task=null;
 $('#more').inert=composer.inert=$('#draftTab').disabled=false;busy(false);badge();
 if(m.kind==='failed'){
   if(m.text)problem(m.text+' 选择已保留，可再次提交。',false);
   else toast('已停止，原稿和选择均已保留。');
   return;
 }
 const r=m.entry.result;
 if(m.kind==='proposal'&&r.prompt){
   if(r.prompt.replace(/\r\n/g,'\n').trim()===editor.value.trim()){
     send('discard',{id:state.id});problem('本次没有形成改动。请调整选择或继续追问。',false);return;
   }
   talk.cache={id:state.id,key:job.cacheKey,entry:m.entry};
   preview(m.entry);return;
 }
 if(m.kind==='discussion')chat.value='';
 talk.afterRevision=false;
 talk.turns.push({user:m.kind==='discussion'?job.user:'修订时需要再确认',topic:job.topic,reply:r.reply,followups:r.questions.map(q=>q.ask)});
 talk.questions=[...r.questions,...talk.questions];
 talk.current=r.questions[0]?.ask||'';
 if(r.understanding)talk.goal=r.understanding;
 drawTalk(true);
}
function diffLines(n,oldText,newText){
 // Longest common subsequence preserves order even when a paragraph occurs twice.
 const lines=s=>s.split(/\r?\n/).map(x=>x.trim()).filter(Boolean);
 const a=lines(oldText),b=lines(newText);
 if(!a.length||!b.length){n.append(el(a.length?'del':'ins',oldText||newText,'answer'));return;}
 if(a.length*b.length>300000){
   n.append(el('strong','当前稿'),el('p',oldText,'answer'),el('strong','修订稿'),el('p',newText,'answer'));return;
 }
 const cells=Array.from({length:a.length+1},()=>new Uint32Array(b.length+1));
 for(let i=a.length-1;i>=0;i--)for(let j=b.length-1;j>=0;j--)
   cells[i][j]=a[i]===b[j]?cells[i+1][j+1]+1:Math.max(cells[i+1][j],cells[i][j+1]);
 let i=0,j=0;
 while(i<a.length||j<b.length){
   if(i<a.length&&a[i]===b[j]){i++;j++;}
   else if(i<a.length&&(j===b.length||cells[i+1][j]>=cells[i][j+1]))n.append(el('del','− '+a[i++].replace(/^[-•*]\s+/,'')));
   else n.append(el('ins','＋ '+b[j++].replace(/^[-•*]\s+/,'')));
 }
}
function preview(entry){
 talk.preview=entry;
 const n=modal(demo?'样例修订预览':'修订预览');dialog.scrollTop=0;
 const info=el('div',undefined,'review');
 const diff=el('div',undefined,'diff');
 diffLines(diff,editor.value,entry.result.prompt);
 const full=el('div',entry.result.prompt,'answer');
 full.hidden=diff.childElementCount>0;
 const header=el('div',undefined,'pendingRow');
 const toggle=btn('查看修订全文',()=>{
   diff.hidden=!diff.hidden;full.hidden=!diff.hidden;
   toggle.textContent=full.hidden?'查看修订全文':'只看改动';
 },'outline');
 toggle.hidden=!full.hidden;
 header.append(el('span',demo?'样例演示 · 本地拼接':'尚未写入 · 请核对改动'),toggle);
 const requirements=fold('所选要求 · '+talk.picks.size+' 项');
 for(const p of chosen())requirements.append(el('p',p.requirement,'included'));
 info.append(header,requirements,diff,full);
 const actions=el('div',undefined,'actions reviewBar');
 const accept=btn('采用修订',()=>{
   if(!talk.preview)return;
   accept.disabled=true;
   if(native)send('accept',{id:state.id});
   else{state.history=[entry,...state.history].slice(0,20);acceptRevision({entry});}
 },'primary');
 accept.id='adopt';
 actions.append(btn('保留原稿',close,'outline'),accept);n.append(info,actions);
}
function acceptRevision(m){
 talk.preview=null;talk.cache=null;close();state.lastTime=null;
 const keepChat=chat.value,turns=talk.turns;
 load(m.entry,true);chat.value=keepChat;talk.turns=turns;talk.afterRevision=true;refresh();
 if(m.warning)problem(m.warning,false);else toast('已采用修订，原版本保留在历史记录中。');
}
dialog.addEventListener('close',()=>{
 if(!dialog.open&&talk)talk.preview=null;
});
chat.oninput=()=>{syncComposer();refresh();};
$('#discuss').onclick=()=>requestTalk('discuss');
$('#preview').onclick=()=>requestTalk('revise');
$('#reviewPlan').onclick=reviewPlan;

function editing(on){
 const before=state.editing;
 const scroller=before?editor:view;
 const ratio=scroller.scrollTop/Math.max(1,scroller.scrollHeight-scroller.clientHeight);
 state.editing=on;
 $('#edit').replaceChildren(el('i'),document.createTextNode(on?'完成':'编辑'));icon($('#edit i'),on?'check':'pen');
 show('#editing',on);show('#body',!on);
 if(on)editor.focus({preventScroll:true});else if(before)paintText(editor.value);
 if(before!==on){
   const target=on?editor:view;
   target.scrollTop=ratio*Math.max(0,target.scrollHeight-target.clientHeight);
 }
 refresh();
}
function busy(on){
 state.busy=on;
 for(const b of $$('[data-mode],#history,#samples,#paste,#fresh,#account,[data-page]:not(#draftTab),#dictation'))b.disabled=on;
 idea.readOnly=extra.readOnly=on;
 $('#run').classList.toggle('busy',on);icon($('#run i'),on?'stop':'shine');
 show('#progress',on);show('#notice',false);clearInterval(tick);body.classList.toggle('streaming',on);
 if(on){
   $('#stage').textContent='正在准备';$('#seconds').textContent='0 s';show('#badge',false);
   tick=setInterval(()=>$('#seconds').textContent=Math.floor((performance.now()-state.started)/1000)+' s',500);
 }else{cancelAnimationFrame(frame);frame=0;}
 refresh();
}
function timing(name){
 const id=state.id,start=state.started;
 requestAnimationFrame(()=>requestAnimationFrame(()=>{
   if(state.id===id)send('timing',{id,name,ms:Math.round(performance.now()-start)});
 }));
}
function updateText(){
 frame=0;const first=!state.raw;state.raw=state.next;
 if(first&&state.raw)setPage('draft');
 body.textContent=state.raw;
 if(!state.first&&state.raw.replace(/\s/g,'').length>=24){state.first=true;timing('first');}
 refresh();
}
function load(e,live=false){
 const earlier=live&&plan?.generating?talk.turns:[];
 clearPlan();
 state.entry=e; state.exported=null;startTalk(e);
 if(earlier.length){talk.turns=earlier;talk.afterRevision=true;}
 if(live)lastRevision=revision;
 draftPosition=0;
 if(!live){setInputs(e);if(e.imageCount)toast('历史不保存原图。需要继续看图时，请重新添加 '+e.imageCount+' 张图片。');state.lastTime=null;$('#meta').title='';}
 editor.value=e.edited||e.result.prompt; e.result.prompt=e.result.prompt.replace(/\r\n/g,'\n');
 e.idea=e.idea.replace(/\r\n/g,'\n');e.extra=(e.extra||'').replace(/\r\n/g,'\n');
 editing(false);$('#extra').placeholder='可在这里更正原始要求，或去「方向讨论」细化当前稿。';
 badge();
 const y=live&&state.page==='draft'?view.scrollTop:0;
 setPage(e.result.prompt?'draft':'options');view.scrollTop=y;
 show('#notice',false);refresh();
 if(live){if(!state.first)timing('first');timing('full');}
}
function receive(m){
 if(m.id!==undefined&&m.id!==state.id)return;
 if((task?.operation==='interview'&&['interview','failed'].includes(m.kind))||
    (plan?.generating&&m.kind==='interview')){receiveInterview(m);return;}
 if(plan?.generating&&m.kind==='failed'){
   plan.generating=false;state.raw=state.next='';body.replaceChildren();busy(false);setPage('options');
   if(m.text)problem(m.text+' 核对的需求已保留。',false);else toast('已停止，需求和选择已保留。');
   return;
 }
 if(m.kind==='accepted'&&talk.preview){acceptRevision(m);return;}
 if(task&&['discussion','proposal','failed'].includes(m.kind)){talkResult(m);return;}
 if(['stage','text','done','failed'].includes(m.kind)&&!state.busy)return;
 switch(m.kind){
  case 'account':
   if(m.models)configure(m.models);
   $('#accountName').textContent=m.label;$('#account').classList.toggle('online',m.ok);
   $('#account').title=m.tip||'检测本机 ChatGPT 登录状态';
   if(m.error&&!state.busy)problem(m.error,false);
   else if(m.ok&&$('#retry').hidden&&!state.busy)show('#notice',false);
   break;
  case 'history': state.history=m.items;if(m.open)historyPanel();break;
  case 'saved': state.exported=editor.value;refresh();toast(m.text);break;
  case 'toast': toast(m.text);break;
  case 'stage':
   $('#stage').textContent=m.text;
   if(m.text.startsWith('正文已到')){if(frame)cancelAnimationFrame(frame);updateText();state.whole=true;body.classList.remove('streaming');refresh();}
   break;
  case 'text':state.next=m.text;if(!frame)frame=requestAnimationFrame(updateText);break;
  case 'failed':busy(false);state.raw='';editing(false);setPage('draft');badge();if(m.text)problem(m.text);else toast('已停止，原文和上一稿已保留。');refresh();break;
  case 'done':
   busy(false);state.lastTime=(performance.now()-state.started)/1000;
   $('#meta').title=m.info||'';load(m.entry,true);if(m.warning)problem(m.warning,false);break;
  case 'pasteImage':{
   const bytes=Uint8Array.from(atob(m.url.split(',')[1]),ch=>ch.charCodeAt(0));
   attach([new Blob([bytes],{type:'image/png'})]);break;
  }
  case 'paste':idea.focus();idea.setRangeText(m.text,idea.selectionStart,idea.selectionEnd,'end');refresh();break;
  case 'test':reset(m.entry);$('#run').click();break;
 }
}
function submit(confirmed=false){
 if(state.busy){cancel();return;}
 if(!activeModel()||pending)return;
 if(plan){
   if(!sameMaterials())continuePlan();else writeAnswer();
   return;
 }
 if(state.mode===2&&state.entry?.mode===2&&sameMaterials()&&editor.value.trim()){
   if(state.page!=='options')setPage('options');
   else if(talk.picks.size)requestTalk('revise');
   else chat.focus();
   return;
 }
 if(pictures.length&&!activeModel().vision){problem('该模型无法读图，请换用支持图片的模型。',false);return;}
 if(!idea.value.trim()&&!pictures.length){idea.focus();problem('先写下想法，或选择一个示例。',false);return;}
 const input=inputs(),old=state.entry;
 input.previous='';
 if(confirmed!==true&&(talk.picks.size||chat.value.trim())){
   if(old?.idea===input.idea&&old.extra===input.extra&&revision===lastRevision){
     if(state.page!=='options')setPage('options');
     else if(talk.picks.size)requestTalk('revise');
     else chat.focus();
     return;
   }
   ask('重新优化会结束当前讨论并清空待修订项，继续吗？',()=>submit(true),'重新优化');return;
 }
 if(old&&revision===lastRevision&&old.idea===input.idea){
   input.decisions=talk.confirmed;input.skipped=[...talk.skipped];
   input.previous=(talk.confirmed.length||old.extra!==input.extra||editor.value!==old.result.prompt)?editor.value:'';
 }
 if(input.idea.length+input.extra.length+input.previous.length>60000){problem('本轮材料超过 6 万字符，请缩短输入后再试。内容未被截断。',false);return;}
 if(old?.imageCount && !pictures.length && old.idea===input.idea && lastRevision===revision){
   problem('历史仅保存文字。请重新添加参考图，或修改原始想法后再以纯文字提交。',false);return;
 }
 const example=demo?replayIndex(input):-1;
 if(demo&&example<0){void carryTask(input);return;}
 if(input.mode===2){interview(input,false,example);return;}
 beginDraft(input,example);
}
function beginDraft(input,example){
 forgetProposal();state.started=performance.now();state.id++;state.first=false;state.whole=false;state.raw=state.next='';state.editing=false;
 body.replaceChildren();busy(true);setPage('draft');
 if(innerWidth<=930||innerHeight<600)$('#result').scrollIntoView({block:'start'});
 if(native)send('generate',{id:state.id,...input});else replay(example,state.id,input);
}
function cancel(){if(!state.busy)return;send('stop',{id:state.id});if(demo)receive({kind:'failed',id:state.id});else $('#stage').textContent='正在停止';}
async function replay(i,id,input){
 const e=structuredClone(window.samples[i]);e.when='样例回放';const d=e.result;
 if(input.operation==='finalize'){
   e.decisions=input.decisions;d.questions=[];
   const additions=input.decisions.filter(s=>s!==plan.sampleOutline);
   if(additions.length)d.prompt+='\n\n样例确认内容\n'+additions.join('\n');
 }
 for(let n=0;n<d.prompt.length;n+=18){
   if(!state.busy||id!==state.id)return;
   receive({kind:'text',text:d.prompt.slice(0,n+18),id});await new Promise(r=>setTimeout(r,42));
 }
 if(!state.busy||id!==state.id)return;
 state.history=[e,...state.history].slice(0,20);receive({kind:'done',entry:e,id});state.lastTime=null;refresh();
}
function sample(i){
 replace(()=>{reset(window.samples[i]);if(demo&&window.samples[i].result)submit();});
}
function recent(parent,name,sub,fn){
 const b=btn('',fn,'recent');b.append(el('strong',name),el('small',sub));parent.append(b);
}
function historyPanel(){
 const n=modal('历史记录');
 n.append(el('p',state.history.length?(demo?'本次演示中的样例。':'最近 20 次生成内容。选择一条即可恢复。'):'还没有生成记录。','hint'));
 for(const e of state.history)recent(n,e.result.title,e.when+'　·　'+modes[e.mode],()=>replace(()=>{close();load(structuredClone(e));}));
 if(state.history.length)n.append(btn('清空历史记录',()=>ask('清空本版本的历史记录？当前窗口和导出文件会保留。',()=>{if(native)send('clear');else state.history=[];},'清空'),'danger'));
}
function preferences(){
 const n=modal('阅读与偏好');
 function option(label,values,key){
   const row=el('div',undefined,'pref'),g=el('div',undefined,'actions');row.append(el('span',label),g);n.append(row);
   values.forEach(([v,title])=>{const b=btn(title,()=>{state.prefs[key]=v;applyPrefs();try{localStorage.setItem('lixu-prefs',JSON.stringify(state.prefs));}catch{}preferences();});b.setAttribute('aria-pressed',v===state.prefs[key]);g.append(b);});
 }
 option('界面主题',[['day','浅苔'],['night','松夜']],'theme');
 option('正文字号',[[15,'小'],[16,'标准'],[18,'大']],'size');
 const note=el('p',demo?'当前为静态样例预览，内容不会发送至 Codex。':'当前窗口通过本机 Codex 使用已登录的 ChatGPT 账号。优化需联网并计入账号用量。历史记录使用 Windows 当前用户加密，导出为明文。','note');n.append(note);
}
function applyPrefs(){document.documentElement.dataset.theme=state.prefs.theme==='night'?'night':'day';document.documentElement.style.setProperty('--size',([15,16,18].includes(state.prefs.size)?state.prefs.size:16)+'px');}
function save(format){
 close();let result=editor.value.trim();
 const d=state.entry.result;
 if(format==='md'){
   result='# '+d.title+'\n\n'+result;
   for(const [label,rows] of [['优化说明',d.changes||[]],['术语解读',d.terms.map(t=>t.term+'　'+t.meaning+' '+(t.use||''))],['执行计划',d.steps],['此前采用的决定',talk.confirmed],['待讨论（未写入正文）',topics().map(q=>q.ask+' '+q.options.map(o=>o.label).join(' / '))]])
      if(rows.length)result+='\n\n## '+label+'\n\n'+rows.map((s,i)=>label==='执行计划'?(i+1)+'. '+s:'- '+s).join('\n');
 }
 if(native)send('export',{text:result,format,title:d.title});
 else {const a=el('a');a.download=d.title+'.'+format;a.href=URL.createObjectURL(new Blob([result],{type:'text/plain;charset=utf-8'}));a.click();setTimeout(()=>URL.revokeObjectURL(a.href),1000);}
}
function focus(){const active=document.body.classList.toggle('focused');$('#focus').title=active?'退出专注阅读':'专注阅读';$('#focus').setAttribute('aria-label',$('#focus').title);icon($('#focus i'),active?'contract':'expand');}



$('#run').onclick=submit;$('#retry').onclick=submit;$('#cancel').onclick=cancel;
$('#dismiss').onclick=()=>show('#notice',false);
$('#focus').onclick=focus;
$('#edit').onclick=()=>editing(!state.editing);
$('#close').onclick=close;
$('#fresh').onclick=()=>replace(()=>{if(document.body.classList.contains('focused'))focus();reset();});
$('#history').onclick=()=>native?send('history'):historyPanel();
$('#settings').onclick=preferences;
$('#account').onclick=()=>{if(native){$('#accountName').textContent='检测登录中';send('check');}else preferences();};
$('#erase').onclick=()=>{idea.focus();idea.select();if(!document.execCommand('delete'))idea.value='';refresh();};
$('#paste').onclick=async()=>{if(native)send('paste');else try{receive({kind:'paste',text:await navigator.clipboard.readText()});}catch{idea.focus();toast('请按 Ctrl + V 粘贴。');}};
$('#dictation').onclick=()=>{idea.focus();toast('现在按 Win + H，使用系统语音输入。');};
$('#copy').onclick=async()=>{
 const text=(state.busy?state.raw:editor.value).trim();if(!text)return;
 if(native)send('copy',{text});else try{await navigator.clipboard.writeText(text);toast('已复制优化稿正文。');}catch{toast('剪贴板暂不可用，请选中正文复制。');}
};
$('#export').onclick=()=>{const n=modal('导出文件');recent(n,'纯文本  .txt','仅包含当前优化稿正文',()=>save('txt'));recent(n,'Markdown  .md','包含优化稿、解读、执行计划和建议',()=>save('md'));};
$('#samples').onclick=()=>{const n=modal('从示例开始');window.samples.forEach((e,i)=>{if(!demo||e.result)recent(n,examples[i],modes[e.mode]+'　·　'+e.idea.slice(0,35)+'…',()=>sample(i));});};
$('#keys').onclick=()=>{const n=modal('快捷键');for(const [title,key] of Object.entries({'开始或继续优化':'Ctrl + Enter','复制提示词':'Ctrl + Shift + C','导出':'Ctrl + S','新建':'Ctrl + N','历史记录':'Ctrl + H','系统语音输入':'Win + H','退出专注或停止生成':'Esc'})){const r=el('div',undefined,'pref');r.append(el('span',title),el('kbd',key));n.append(r);}};
$$('[data-example]').forEach(b=>b.onclick=()=>sample(+b.dataset.example));
$$('[data-mode]').forEach(b=>b.onclick=()=>switchMode(+b.dataset.mode));
$$('[data-page]').forEach(b=>b.onclick=()=>setPage(b.dataset.page));
for(const field of [idea,extra,editor])field.addEventListener('input',refresh);
document.addEventListener('keydown',e=>{
 if(e.isComposing||dialog.open)return;
 if(e.key==='Escape'){if(state.busy)cancel();else if(state.editing)editing(false);else if(document.body.classList.contains('focused'))focus();return;}
 if(e.target.matches('[data-page]')&&['ArrowLeft','ArrowRight'].includes(e.key)){e.preventDefault();const tabs=$$('[data-page]'),i=(tabs.indexOf(e.target)+(e.key==='ArrowLeft'?3:1))%4;tabs[i].focus();tabs[i].click();return;}
 if(!e.ctrlKey||e.repeat)return;
 if(e.target===chat&&e.key==='Enter'){e.preventDefault();if(!state.busy&&chat.value.trim())$('#discuss').click();return;}
 const target=e.shiftKey&&e.key.toLowerCase()==='c'?'copy':({Enter:'run',s:'export',h:'history',n:'fresh'})[e.key];
 if(target){e.preventDefault();if(!(target==='run'&&state.busy))$('#'+target).click();}
});
try{Object.assign(state.prefs,JSON.parse(localStorage.getItem('lixu-prefs')||'{}'));}catch{}
applyPrefs();reset();if(innerHeight<610&&innerWidth>930)$('#extraBox').open=false;
if(native){native.addEventListener('message',e=>receive(e.data));send('ready');}
else{show('#chat',false);show('#discuss',false);$('#chatHint').textContent='静态样例仅演示选择与修订。请在桌面版继续对话。';configure([{model:'demo',label:'样例回放',efforts:['low','medium','high','xhigh'],standard:'medium'}]);show('#demoNotice',true);$('#accountName').textContent='样例预览';$('#privacy').textContent='样例仅在当前页面回放，不连接个人账号';}
})();
