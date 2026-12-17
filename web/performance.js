// Keep each round independently expandable. Return to the exact source link.
const rounds = Array.from(document.querySelectorAll('details[id]'));
for (const round of rounds) {
  const origin = document.querySelector('a[href="#' + round.id + '"]');
  if (!origin) continue;
  origin.id = 'row-' + round.id;
  origin.addEventListener('click', () => {
    round.open = true;
    round.querySelector('summary').focus();
  });
  const back = document.createElement('a');
  back.href = '#' + origin.id;
  back.textContent = '返回本轮指标';
  back.addEventListener('click', () => origin.focus());
  round.querySelector('summary').after(back);
  round.append(back.cloneNode(true));
}
const collapse = document.createElement('button');
collapse.textContent = '全部收起';
collapse.addEventListener('click', () => {
  document.querySelectorAll('details[open]').forEach(node => { node.open = false; });
});
document.querySelector('.scroll').after(collapse);
const initial = rounds.find(detail => '#' + detail.id === location.hash);
if (initial) initial.open = true;

{
 const table=document.querySelector('table:has(tbody)');
 const rows=Array.from(table.tBodies[0].rows).map(r=>Array.from(r.cells,c=>c.textContent.trim()));
 const pairs=rows.filter(r=>r.length>=5&&[r[1],r[4]].every(x=>Number.isFinite(+x)));
 if(pairs.length){
  const max=Math.max(...pairs.flatMap(r=>[+r[1],+r[4]]),1);
  const plot=document.createElement('section');
  plot.id='pairs';
  plot.innerHTML='<h2>完整耗时 · '+pairs.length+' 组配对</h2><p>蓝点为旧版，橙点为新版，单位为秒。仅反映这几轮实测。</p>';
  for(const [label,a,,,b]of pairs){
   const row=document.createElement('div');
   row.style='margin:12px 0';
   row.textContent=label+'　'+a+' → '+b+' 秒';
   const x=95*a/max,y=95*b/max;
   row.insertAdjacentHTML('beforeend',`<div style="position:relative;height:18px;background:#eeeae2;border-radius:8px;margin-top:4px"><i style="position:absolute;top:8px;height:2px;background:#516475;left:${Math.min(x,y)}%;width:${Math.abs(x-y)}%"></i><i style="position:absolute;left:${x}%;top:1px;background:#16557a;width:11px;height:11px;border-radius:50%"></i><i style="position:absolute;left:${y}%;top:6px;background:#bd4b19;width:11px;height:11px;border-radius:50%"></i></div>`);
   plot.append(row);
  }
  table.parentElement.before(plot);
 }
}
