const settings={}
let prefsReady=false
async function restoreSettings(){
 try{Object.assign(settings,await api('preferences'));prefsReady=true;applySettings(false)}
 catch(e){notify(e.message)}
}
async function saveSettings(){
 if(!prefsReady)throw Error('Réglages indisponibles')
 await api('save_preferences',JSON.stringify(settings))
}
const scrolls=new Map(),unread=new Set(),pendingFiles=new Map()
let readOnly=false,liveSeq=0,liveInfo={},liveBot='',queued=false,typingTimer
function notify(text){
 $('toast').textContent=text;clearTimeout(notify.timer);notify.timer=setTimeout(()=>$('toast').textContent='',3800)
}
function safeLink(url,label){
 try{let u=new URL(url);if(['http:','https:'].includes(u.protocol)&&!u.username&&!u.password){
  let a=el('a',label);a.href=u.href;a.title=u.hostname;a.rel='noopener noreferrer';a.target='_blank';return a
 }}catch{}
 return el('span',label)
}
function timestamp(n,t){
 const date=new Date(Number(n)*1000)
 if(!Number.isFinite(date.getTime()))return 'Date invalide'
 if(t==='R'){
  let s=(date-Date.now())/1000
  for(let [unit,k] of [['year',31536000],['month',2592000],['day',86400],['hour',3600],['minute',60],['second',1]])
   if(Math.abs(s)>=k||k===1)return new Intl.RelativeTimeFormat('fr',{numeric:'auto'}).format(Math.round(s/k),unit)
 }
 let opts={t:{timeStyle:'short'},T:{timeStyle:'medium'},d:{dateStyle:'short'},D:{dateStyle:'long'},F:{dateStyle:'full',timeStyle:'short'}}
 return date.toLocaleString('fr-FR',opts[t]||{dateStyle:'long',timeStyle:'short'})
}
function inline(parent,source,m={},depth=0){
 if(depth>5){parent.append(source);return}
 const pattern=/\\.|\x60[^\x60\n]+\x60|\*\*\*.+?\*\*\*|\*\*.+?\*\*|__.+?__|~~.+?~~|\|\|.+?\|\||\*[^*]+\*|_[^_]+_|\[[^\]\n]+\]\(https?:\/\/[^\s)]+\)|<(?:(?:@!?|@&|#)\d+|a?:\w+:\d+|t:-?\d+(?::[tTdDfFR])?)>|https?:\/\/[^\s<>]+/g
 let cursor=0
 for(let match of source.matchAll(pattern)){
  let s=match[0];parent.append(source.slice(cursor,match.index));cursor=match.index+s.length
  if(s[0]==='\\'){parent.append(s.slice(1));continue}
  if(s[0]==='['){let cut=s.indexOf('](');parent.append(safeLink(s.slice(cut+2,-1),s.slice(1,cut)));continue}
  if(s.startsWith('http')){parent.append(safeLink(s,s));continue}
  if(s[0]==='<'){
   let id=s.match(/\d+/)[0],parts=s.slice(1,-1).split(':')
   if(parts[0]==='t'){parent.append(el('span',timestamp(parts[1],parts[2]),'mention'));continue}
   if(parts.length===3){let i=el('img','','emoji');i.alt=':'+parts[1]+':';i.loading='lazy';i.src='https://cdn.discordapp.com/emojis/'+parts[2]+(parts[0]?' .gif'.trim():'.png');parent.append(i);continue}
   let c=channels.find(x=>x.id===id),r=m.roleRefs?.[id]
   if(s[1]==='#'&&c)parent.append(btn('#'+c.name,()=>openChannel(c,true),'mention'))
   else if(r){let span=el('span','@'+r[0],'mention');displayColor(span,r[1]);parent.append(span)}
   else if(m.mentions?.[id]&&guild)parent.append(btn('@'+m.mentions[id],()=>profile('member',id),'mention'))
   else parent.append(s)
   continue
  }
  let mark=s.match(/^(\*{1,3}|_{1,2}|~~|\|\||\x60)/)[0]
  let node=el(({'***':'strong','**':'strong','__':'u','~~':'del'})[mark]||'em')
  let inner=s.slice(mark.length,-mark.length)
  if(mark==='||'){node=btn('',()=>node.classList.toggle('revealed'),'spoiler')}
  if(mark.charCodeAt(0)===96)node=el('code',inner)
  else inline(node,inner,m,depth+1)
  if(mark==='***')node.style.fontStyle='italic'
  parent.append(node)
 }
 parent.append(source.slice(cursor))
}
function formatText(text,m={}){
 let root=el('div','','body'),multi=false
 for(let [i,chunk] of String(text).split('\x60\x60\x60').entries()){
  if(i%2){
   let code=el('pre','','source'),raw=chunk.replace(/^[\w+-]{0,20}\n/,'')
   code.append(btn('Copier',()=>copyText(raw)))
   for(let word of raw.split(/(\b(?:for|const|function|return|class|let|def|if|else|import|var|true|false|null|await|async|from|in)\b)/g).entries())code.append(word[0]%2?el('b',word[1]):word[1])
   root.append(code);continue
  }
  for(let line of chunk.split('\n')){
   let prefix=line.match(/^(#{1,3}|>>>|>|-#|[-*]|\d+\.) /)?.[1]||''
   if(prefix==='>>>')multi=true
   let row=el(multi||prefix.startsWith('>')?'blockquote':prefix.startsWith('#')?'h'+prefix.length:prefix==='-#'?'small':'div')
   if(prefix)line=line.slice(prefix.length+1)
   if(['-','*'].includes(prefix))line='• '+line
   if(prefix.endsWith('.'))line=prefix+' '+line
   inline(row,line||'\u200b',m);root.append(row)
  }
 }
 return root
}
async function copyText(s){try{await navigator.clipboard.writeText(s);notify('Copié')}catch{notify('Copie impossible')}}
function zoom(url){
 let i=image(url);i.className='fullImage'
 let slider=el('input');slider.type='range';slider.min=50;slider.max=300;slider.value=100;slider.oninput=()=>i.style.width=slider.value+'%'
 let frame=el('div','','zoom');frame.append(i)
 showInfo('Image',[frame,slider,rowOf(btn('Copier le lien',()=>copyText(url)),safeLink(url,'Ouvrir l’original ↗'))])
}
function asset(file){
 let card=el('div','','asset')
 if(!cdn(file.url))return el('small','Ressource indisponible')
 let type=file.type||'',media
 if(/^image\/(png|jpeg|webp|gif|avif)/.test(type)){
  media=image(file.url);media.className='picture';media.loading='lazy';media.onclick=()=>zoom(file.url)
 }else if(/^(audio|video)\//.test(type)){
  media=el(type.startsWith('audio')?'audio':'video');media.src=file.url;media.controls=true;media.preload='metadata'
  if(file.wave){
   let bar=el('div','','wave'),bytes=atob(file.wave)
   for(let j=0;j<bytes.length;j+=Math.max(1,Math.ceil(bytes.length/80))){let mark=el('i');mark.style.height=(2+bytes.charCodeAt(j)/10)+'px';bar.append(mark)}
   card.append(bar)
  }
 }
 if(media){media.onerror=()=>{media.replaceWith(el('small','Média indisponible. Actualise le message.'))};card.append(media)}
 if(file.name)card.append(safeLink(file.url,file.name+(file.size?' · '+Math.ceil(file.size/1024)+' Kio':'')))
 if(file.spoiler){let cover=btn('Afficher le fichier masqué',()=>cover.replaceWith(card));return cover}
 return card
}
function richEmbed(e,m={}){
 const box=el('div','','embedCard')
 if(Number.isInteger(e.color))box.style.borderLeftColor='#'+e.color.toString(16).padStart(6,'0')
 function picture(obj,cls){
  let url=obj?.proxy_url||obj?.url
  if(!url)return null
  if(typeof url!=='string')return el('small','URL invalide')
  if(!cdn(url)&&!url.startsWith('blob:'))return safeLink(url,'Image externe ↗')
  let i=image(url);i.className=cls;i.alt='Image';if(url.startsWith('blob:'))i.src=url;else i.onclick=()=>zoom(url);return i
 }
 if(e.thumbnail?.url)box.append(picture(e.thumbnail,'thumb'))
 if(e.author?.name){
  let row=el('div','','embedBy')
  if(e.author.icon_url)row.append(picture({url:e.author.icon_url,proxy_url:e.author.proxy_icon_url},'miniIcon'))
  row.append(e.author.url?safeLink(e.author.url,e.author.name):el('b',e.author.name));box.append(row)
 }
 if(e.title){let t=e.url?safeLink(e.url,''):el('b');t.classList.add('embedTitle');inline(t,String(e.title),m);box.append(t)}
 if(e.description)box.append(formatText(e.description,m))
 let grid=el('div','','embedGrid')
 for(let f of e.fields||[]){
  let item=el('div','','embedField'),name=el('b')
  if(!f.inline)item.style.gridColumn='1/-1'
  inline(name,String(f.name||''),m);item.append(name,formatText(f.value||'',m));grid.append(item)
 }
 box.append(grid)
 if(e.image?.url)box.append(picture(e.image,'picture'))
 if(e.footer?.text||e.timestamp){
  let row=el('div','','embedBy')
  if(e.footer?.icon_url)row.append(picture({url:e.footer.icon_url,proxy_url:e.footer.proxy_icon_url},'miniIcon'))
  row.append(el('small',[e.footer?.text,e.timestamp?new Date(e.timestamp).toLocaleString('fr-FR'):''].filter(Boolean).join(' • ')));box.append(row)
 }
 return box
}
function renderExtras(body,m){
 for(let f of m.files)body.append(asset(f))
 for(let f of m.stickers||[])body.append(asset({...f,type:'image/png'}))
 for(let e of m.rich||[])body.append(richEmbed(e,m))
 if(!m.rich)for(let s of m.embeds)body.append(el('div',s,'quote'))
 if(m.poll){
  body.append(el('b',m.poll.question))
  let total=m.poll.answers.reduce((n,a)=>n+a[1],0)
  for(let [name,v] of m.poll.answers)body.append(el('div',name+' · '+v+' ('+Math.round(100*v/(total||1))+' %)', 'quote'))
 }
 function component(c){
  if(c.content)body.append(formatText(c.content,m))
  if(c.url){let link=safeLink(c.url,(c.label||'Lien')+' ↗');link.className='embedLink';body.append(link)}
  else if(c.label||c.placeholder)body.append(el('small',(c.label||c.placeholder)+' · interaction réservée au client Discord'))
  for(let item of c.components||[])component(item)
 }
 for(let c of m.components||[])component(c)
 for(let r of m.reactions){
  let cut=r.lastIndexOf(' ')
  body.append(btn(r,async()=>{try{showInfo('Réactions',[el('pre',(await api('reactors',channel.id,m.id,r.slice(0,cut))).join('\n'))])}catch(e){error(e)}},'mention'))
 }
}
function showInfo(title,items){dialog(title,items,async()=>[]);$('ok').hidden=true}
function jump(id){
 const a=document.getElementById('msg'+id)
 if(!a){notify('Message hors des éléments chargés. Charge les messages précédents.');return}
 if($('modal').open)$('modal').close()
 a.scrollIntoView({block:'center'});a.animate([{background:'#5865f277'},{background:'transparent'}],1400)
}
function canWrite(){return !!channel&&!isCovered()&&!readOnly&&channel.write!==false&&['dm','text','voice'].includes(channel.kind)}
function writeState(){
 $('draft').disabled=$('send').disabled=sending||!canWrite()
 $('draft').placeholder=readOnly?'Mode lecture seule':channel?.write===false?'Permission d’envoi manquante':channel?'Message · '+channel.name:'Choisis un salon'
}
function rememberScroll(){if(channel)scrolls.set(channel.id,$('log').scrollTop)}
function queueFiles(list){
 if(!canWrite())return notify('Envoi indisponible')
 let files=[...(pendingFiles.get(channel.id)||[]),...list]
 if(files.length>10||files.reduce((n,f)=>n+f.size,0)>10*1024**2)return notify('Maximum 10 fichiers et 10 Mio au total.')
 pendingFiles.set(channel.id,files);showFiles()
}
function showFiles(){
 let root=$('uploads');root.replaceChildren()
 for(let [i,file] of (pendingFiles.get(channel?.id)||[]).entries()){
  let b=btn(file.name+' ×',()=>{pendingFiles.get(channel.id).splice(i,1);showFiles()})
  root.append(b)
 }
}
async function publish(text,embed=null){
 if(mode?.op==="edit_msg")throw Error("Termine la modification en cours.")
 let attachments=pendingFiles.get(channel.id)||[]
 let args=[channel.id,text,mode?.m.id||'',embed?JSON.stringify(embed):'']
 for(let file of attachments){
  let data=await new Promise((ok,fail)=>{let r=new FileReader();r.onload=()=>ok(r.result.split(',')[1]);r.onerror=()=>fail(Error('Lecture impossible'));r.readAsDataURL(file)})
  args.push(file.name.replace(/[^\w. ()-]/g,'_')+':'+data)
 }
 await api('publish',...args)
 pendingFiles.delete(args[0]);showFiles()
}
function searchMessages(){
 const q=el('input'),out=el('div');q.placeholder='Rechercher dans les messages chargés'
 q.oninput=()=>{out.replaceChildren();for(let m of messages.filter(m=>m.text.toLowerCase().includes(q.value.toLowerCase())).slice(-80).reverse())out.append(btn(m.name+' · '+m.text.slice(0,100),()=>jump(m.id)))}
 showInfo('Recherche',[q,out]);q.oninput();q.focus()
}
async function pins(){
 if(!channel)return
 try{
  let list=await api('pins',channel.id)
  showInfo('Épingles',list.length?list.map(m=>btn(m.name+' · '+m.text,()=>jump(m.id))):[el('p','Aucun message épinglé.')])
 }catch(e){error(e)}
}
function pollEditor(){
 if(!canWrite())return notify('Envoi indisponible')
 const target=channel.id,box=el('div'),q=field(box,'Question','',300)
 const answers=el('textarea');answers.placeholder='Une réponse par ligne · 2 à 10 choix';answers.rows=6;answers.style.width='100%';box.append(answers)
 const hours=selectField(box,'Durée',[['1 heure','1'],['4 heures','4'],['8 heures','8'],['1 jour','24'],['3 jours','72'],['7 jours','168']],'24')
 const multiple=switchField(box,'Plusieurs réponses possibles',false)
 dialog('Sondage · '+channel.name,[box],async()=>{
  if(target!==channel?.id)throw Error('La conversation a changé.')
  const list=answers.value.split('\n').map(s=>s.trim()).filter(Boolean)
  const result=await api('send_poll',target,q.value.trim(),hours.value,multiple.checked?'1':'0',...list)
  await load();return result
 })
}
function editEmbed(){
 if(!canWrite()||mode?.op==='edit_msg')return notify('Choisis un salon accessible et termine la modification en cours.')
 const target=channel.id,root=el('div','','studio'),left=el('div','','studioLeft'),right=el('div','','studioRight'),preview=el('div'),form=el('div'),tabs=el('div','','studioBar'),notice=el('div','','studioNote'),meter=el('strong'),json=el('textarea')
 const localImages=new Map()
 for(const f of pendingFiles.get(target)||[]){
  if(!['image/png','image/jpeg','image/webp','image/gif'].includes(f.type))continue
  const name=f.name.replace(/[^\w. ()-]/g,'_')
  if(!localImages.has(name))localImages.set(name,URL.createObjectURL(f))
 }
 const fresh=()=>({color:0x5865f2,fields:[]})
 let cards=[fresh()],index=0,buttons=[],last,emojis=[],emojiStatus=guild?'Chargement…':'Émojis standards en MP'
 const pack=()=>({embeds:cards,buttons})
 function group(parent,label,open=false){
  const box=el('details');box.open=open;box.append(el('summary',label));parent.append(box);return box
 }
 function input(parent,obj,key,name,max=256,rows=0,type='text'){
  const wrap=el('label'),t=el(rows?'textarea':'input')
  if(rows)t.rows=rows;else t.type=type
  t.maxLength=max;t.value=obj[key]??'';t.placeholder=name;t.setAttribute('aria-label',name)
  if(rows||type==='text')t.onfocus=()=>last=t
  t.oninput=()=>{if(t.value)obj[key]=t.value;else delete obj[key];draw()}
  wrap.append(el('small',name),t);parent.append(wrap);return t
 }
 const tools=el('div','','studioBar'),picker=el('details'),grid=el('div','','emojiGrid'),q=el('input')
 q.placeholder='Rechercher un émoji';picker.append(el('summary','☺  Émojis du serveur'),q,grid)
 function insert(value,mark=false){
  if(!last||!form.contains(last))last=form.querySelector('textarea')
  const t=last,a=t.selectionStart,b=t.selectionEnd
  const str=mark?value+t.value.slice(a,b)+value:value
  if(t.value.length-b+a+str.length>t.maxLength){notice.textContent='Limite de ce champ atteinte.';return}
  t.setRangeText(str,a,b,'end');if(mark)t.setSelectionRange(a+value.length,b+value.length)
  t.dispatchEvent(new Event('input'));t.focus()
 }
 function paintEmoji(){
  grid.replaceChildren()
  for(let v of ['🔥','✨','❤️','✅','📣','🎉','💎','👋','🚀','⭐'])grid.append(btn(v,()=>insert(v)))
  for(let e of emojis.filter(e=>e.name.toLowerCase().includes(q.value.toLowerCase()))){
   const b=btn('',()=>insert(e.code)),i=image(e.url);i.className='emoji';i.alt=e.name;b.title=e.name;b.append(i);grid.append(b)
  }
  if(emojiStatus)grid.append(el('small',emojiStatus))
 }
 q.oninput=paintEmoji;paintEmoji()
 if(guild)api('embed_emojis',guild.id).then(list=>{emojis=list;emojiStatus=list.length?'':'Aucun émoji utilisable';paintEmoji()}).catch(e=>{emojiStatus=e.message;paintEmoji()})
 for(let [label,mark] of [['Gras','**'],['Italique','*'],['Souligné','__'],['Spoiler','||'],['Code',String.fromCharCode(96)]])tools.append(btn(label,()=>insert(mark,true)))
 function controls(parent,list,i){
  const bar=el('div','','studioBar')
  for(let [name,d] of [['↑',-1],['↓',1]])if(list[i+d])bar.append(btn(name,()=>{[list[i],list[i+d]]=[list[i+d],list[i]];build()}))
  bar.append(btn('Retirer',()=>{list.splice(i,1);build()}));parent.append(bar)
 }
 function build(){
  let c=cards[index];last=null;form.replaceChildren();tabs.replaceChildren()
  cards.forEach((v,i)=>tabs.append(btn('Embed '+(i+1),()=>{index=i;build()},i===index?'primary':'')))
  if(cards.length<10)tabs.append(btn('+ Embed',()=>{index=cards.push(fresh())-1;build()}))
  if(cards.length>1)tabs.append(btn('Supprimer cet embed',()=>{cards.splice(index,1);index=Math.max(0,index-1);build()}))
  let color=el('input');color.type='color';color.value='#'+(c.color??0x5865f2).toString(16).padStart(6,'0')
  color.oninput=()=>{c.color=parseInt(color.value.slice(1),16);draw()}
  form.append(rowOf(el('b','Couleur'),color,btn('Sans couleur',()=>{delete c.color;draw()})))
  input(form,c,'title','Titre');input(form,c,'description','Description',4096,5)
  let meta=group(form,'Auteur, liens et images',!!(c.author||c.image||c.thumbnail||c.url))
  input(meta,c,'url','Lien du titre',2048,0,'url')
  function part(key,prop,label,limit=2048){
   let obj=c[key]||{}
   const t=input(meta,obj,prop,label,limit,0,prop==='name'||prop==='text'?'text':'url')
   t.addEventListener('input',()=>{let value={...c[key],[prop]:t.value};if(!t.value)delete value[prop];if(Object.keys(value).length)c[key]=value;else delete c[key];draw()})
  }
  part('author','name','Nom de l’auteur',256);part('author','url','Lien de l’auteur');part('author','icon_url','Icône de l’auteur')
  part('thumbnail','url','Miniature · URL');part('image','url','Grande image · URL')
  if(localImages.size){
   for(const [key,name] of [['image','Grande image'],['thumbnail','Miniature']]){
    let select=selectField(meta,name+' · fichier joint',[['Choisir un fichier',''],...[...localImages.keys()].map(n=>[n,'attachment://'+n])],c[key]?.url)
    select.onchange=()=>{if(select.value){c[key]={url:select.value};build()}}
   }
  }else meta.append(el('small','Pour utiliser une image locale, joins-la au message avant d’ouvrir l’éditeur. Les images externes hors CDN restent des liens dans l’aperçu.'))
  c.fields??=[]
  const fields=group(form,'Champs · '+c.fields.length+' / 25',!!c.fields.length)
  c.fields.forEach((f,i)=>{
   const card=el('div','','editBlock');fields.append(card)
   input(card,f,'name','Nom du champ '+(i+1));input(card,f,'value','Valeur',1024,3)
   const check=switchField(card,'En ligne',!!f.inline);check.onchange=()=>{f.inline=check.checked;draw()}
   controls(card,c.fields,i)
  })
  if(c.fields.length<25)fields.append(btn('+ Champ',()=>{c.fields.push({});build();form.querySelectorAll('.editBlock input')[2*(c.fields.length-1)]?.focus()}))
  meta=group(form,'Pied de page et date',!!(c.footer||c.timestamp))
  part('footer','text','Pied de page');part('footer','icon_url','Icône du pied de page')
  let dt=el('input');dt.type='datetime-local'
  if(c.timestamp){const d=new Date(c.timestamp);dt.value=new Date(+d-d.getTimezoneOffset()*60000).toISOString().slice(0,16)}
  dt.oninput=()=>{if(dt.value)c.timestamp=new Date(dt.value).toISOString();else delete c.timestamp;draw()}
  meta.append(dt,btn('Maintenant',()=>{c.timestamp=new Date().toISOString();build()}))
  const actions=group(form,'Boutons du message · '+buttons.length+' / 25',!!buttons.length)
  actions.append(el('small','5 par ligne. Les réponses privées fonctionnent pendant cette session du bot. Les liens restent actifs.'))
  buttons.forEach((v,i)=>{
   let box=el('div','','editBlock');actions.append(box)
   let style=selectField(box,'Action',[['Lien externe','link'],['Réponse · bleu','primary'],['Réponse · gris','secondary'],['Réponse · vert','success'],['Réponse · rouge','danger']],v.style)
   style.onchange=()=>{v.style=style.value;build()}
   input(box,v,'label','Libellé',80);input(box,v,'emoji','Émoji facultatif',100)
   if(v.style==='link')input(box,v,'url','URL du bouton',2048,0,'url')
   else input(box,v,'response','Réponse privée',2000,3)
   controls(box,buttons,i)
  })
  if(buttons.length<25)actions.append(btn('+ Bouton',()=>{buttons.push({style:'link'});build();form.querySelectorAll('[aria-label="Libellé"]')[buttons.length-1].focus()}))
  draw()
 }
 function draw(){
  let size=0;preview.replaceChildren()
  if($('draft').value)preview.append(formatText($('draft').value))
  for(let c of cards){
   for(let val of [c.title,c.description,c.author?.name,c.footer?.text,...c.fields.flatMap(f=>[f.name,f.value])])size+=val?.length||0
   const sample=structuredClone(c)
   for(let k of ['thumbnail','image']){
    let url=sample[k]?.url
    if(typeof url==='string'&&url.startsWith('attachment://'))sample[k].proxy_url=localImages.get(url.slice(13))
   }
   preview.append(richEmbed(sample))
  }
  let bar
  buttons.forEach((v,i)=>{
   if(i%5===0){bar=el('div','','studioBar');preview.append(bar)}
   const b=btn('',()=>{notice.textContent=v.style==='link'?v.url||'URL manquante':v.response||'Réponse manquante'},'sample '+v.style)
   if(v.emoji)inline(b,v.emoji+' ');b.append((v.label||'Bouton')+(v.style==='link'?' ↗':''));bar.append(b)
  })
  meter.textContent=size.toLocaleString('fr-FR')+' / 6 000';meter.style.color=size>6000?'#ff808c':'#a8b5ff'
  json.value=JSON.stringify(pack(),null,2)
 }
 function restore(x){
  try{
   const data=structuredClone(x),items=data.embeds||[data],links=data.buttons||[]
   if(!Array.isArray(items)||!items.length||items.length>10||!Array.isArray(links)||links.length>25||links.some(v=>!v||typeof v!=='object'))throw Error()
   for(let c of items){
    if(!c||typeof c!=='object'||Array.isArray(c)||c.timestamp&&isNaN(Date.parse(c.timestamp)))throw Error()
    c.fields??=[]
    if(!Array.isArray(c.fields)||c.fields.length>25||c.fields.some(f=>!f||typeof f!=='object'))throw Error()
    for(let k of ['image','author','thumbnail','footer'])if(c[k]&&(typeof c[k]!=='object'||Array.isArray(c[k])))throw Error()
   }
   cards=items;buttons=links;index=0;build();notice.textContent='Modèle chargé.'
  }catch{notice.textContent='Modèle invalide.'}
 }
 let advanced=group(left,'JSON · import et export');json.rows=7
 advanced.append(json,btn('Importer JSON',()=>{try{restore(JSON.parse(json.value))}catch{notice.textContent='JSON invalide.'}}),btn('Copier JSON',()=>copyText(json.value)))
 left.prepend(tabs,tools,picker,form)
 preview.className='body'
 const save=btn('Enregistrer le modèle',async()=>{try{settings.template=structuredClone(pack());await saveSettings();notice.textContent='Modèle enregistré.'}catch(e){notice.textContent=e.message}})
 right.append(rowOf(el('b','APERÇU'),meter),rowOf(image(bot.avatar),el('b',bot.name),el('span','BOT','tag')),preview,notice,rowOf(save,btn('Charger',()=>restore(settings.template))))
 root.append(left,right);build()
 dialog('Créer un message enrichi · '+channel.name,[root],async()=>{
  if(channel?.id!==target||!canWrite())throw Error('Conversation indisponible.')
  await publish($('draft').value,pack());drafts.delete(target);cancel();await load();return ['Envoyé.']
 })
 $('ok').textContent='Envoyer le message'
 $('modal').addEventListener('close',()=>{for(let url of localImages.values())URL.revokeObjectURL(url);$('ok').textContent='Confirmer'},{once:true})
}
function applySettings(save=true){
 document.body.classList.toggle('light',!!settings.light);document.body.classList.toggle('compact',!!settings.compact)
 document.body.classList.toggle('still',!!settings.still)
 document.documentElement.style.setProperty('--navWidth',(settings.width||245)+'px')
 if(save&&prefsReady)saveSettings().catch(e=>notify(e.message))
}
function dashboardMenu(){
 let box=el('div')
 let line=el('p',bot?.name+' · '+(liveInfo.latency??'—')+' ms · '+Math.floor((liveInfo.uptime||0)/60)+' min')
 box.append(line)
 if(liveInfo.intents)box.append(el('small','Intents actifs · '+liveInfo.intents.join(', '),'dim'))
 for(let [key,label] of [['compact','Affichage compact'],['light','Thème clair'],['still','Réduire les animations']]){
  let node=switchField(box,label,!!settings[key]);node.onchange=()=>{settings[key]=node.checked;applySettings()}
 }
 let ro=switchField(box,'Lecture seule · session web',readOnly)
 ro.onchange=async()=>{try{readOnly=await api('readonly',ro.checked?'1':'0');writeState();if(messages.length&&!isCovered())render()}catch(e){ro.checked=readOnly;notify(e.message)}}
 box.append(el('p','Ctrl + K · navigation    Ctrl + F · messages chargés','dim'))
 let recent=el('pre')
 box.append(btn('Activité de la session',async()=>{try{recent.textContent=(await api('diagnostics')).join('\n')||'Aucune action enregistrée.'}catch(e){notify(e.message)}}),recent)
 showInfo('Préférences et diagnostic',[box])
}
function quick(){
 let q=el('input'),out=el('div');q.placeholder='Serveur ou salon'
 q.oninput=()=>{out.replaceChildren();let matches=[...bot.guilds.map(g=>[g.name,()=>choose(g)]),...channels.filter(c=>c.kind!=='category').map(c=>['# '+c.name,()=>openChannel(c,true)])].filter(([name])=>name.toLowerCase().includes(q.value.toLowerCase()))
 for(let [name,fn] of matches.slice(0,40))out.append(btn(name,()=>{$('modal').close();fn()}))}
 q.onkeydown=e=>{if(e.key==='Enter')out.firstChild?.click()}
 showInfo('Accès rapide',[q,out]);q.oninput();q.focus()
}
async function live(){
 if(!bot||live.busy||document.hidden)return
 live.busy=true
 try{
  let data=await api('pulse',String(liveSeq))
  if(!data?.events)return
  let first=!liveBot;liveBot=bot.id;liveInfo=data;liveSeq=data.seq;if(readOnly!==data.readonly){readOnly=data.readonly;writeState();if(messages.length&&!isCovered())render()}
  $('status').textContent='● En ligne · '+(data.latency??'—')+' ms'+(readOnly?' · Lecture seule':'')
  let reload=data.missed,structure=false,servers=false,mail=false
  for(let [,event,g,c,detail] of data.events){
   if(first)continue
   if(event==='typing'&&channel?.id===c&&detail!==bot.name){
    $('typing').textContent=detail+' écrit…';clearTimeout(typingTimer);typingTimer=setTimeout(()=>$('typing').textContent='',5000);continue
   }
   if(c===channel?.id){
    if(event==='raw_message_delete'){messages=messages.filter(m=>m.id!==detail);$('msg'+detail)?.remove()}
    reload=true
   }else if(event==='message'&&detail!=='own'){unread.add(c);sidebar()}
   if(!g&&event==='message')mail=true
   if(g===guild?.id&&!c)structure=true
   if(['guild_join','guild_remove','resumed','ready'].includes(event))servers=true
  }
  if(servers)await home()
  else if(structure&&guild)await refreshChannels(guild)
  if(mail&&dmMode)refreshDM()
  if(reload&&channel&&!isCovered()&&!mutedRooms.has(channel.id))await load(false,true)
 }catch(e){$('status').textContent=e.message; if(e.message.includes('expirée'))$('error').textContent=e.message}
 finally{live.busy=false}
}
function composer(){
 let bar=el('div','','formatBar'),counter=el('small'),files=el('input'),suggest=el('div','','suggest')
 files.type='file';files.multiple=true;files.hidden=true;files.onchange=()=>{queueFiles(files.files);files.value=''}
 let t=$('draft')
 function insert(before,after=''){
  let a=t.selectionStart,b=t.selectionEnd
  if(t.value.length+before.length+after.length>2000)return
  t.setRangeText(before+t.value.slice(a,b)+after,a,b,'end');t.focus();t.dispatchEvent(new Event('input'))
 }
 bar.append(files,btn('＋ Fichier',()=>files.click()),btn('☺',()=>{
  let group=el('div');for(let emoji of ['😀','😂','😍','👍','❤️','🎉','🔥','👏','✨','🥑','✅','👀','😅','🤝','💙','🚀'])group.append(btn(emoji,()=>{$('modal').close();insert(emoji)}))
  showInfo('Émojis',[group])}))
 for(let [label,mark] of [['𝐁','**'],['𝑰','*'],['S̶','~~'],['◉','||'],['<>','\x60']])bar.append(btn(label,()=>insert(mark,mark)))
 bar.append(btn('Aperçu',()=>showInfo('Aperçu',[formatText(t.value)])),btn('Embed',editEmbed),btn('Sondage',pollEditor),counter)
 $('compose').prepend(bar,el('div','','uploads'),suggest);$('compose').querySelector('.uploads').id='uploads'
 t.addEventListener('input',()=>{
  counter.textContent=t.value.length+'/2000';suggest.replaceChildren()
  let match=t.value.slice(0,t.selectionStart).match(/(?:^|\s)([@#:])([\wÀ-ÿ-]*)$/)
  if(!match)return
  let known=new Map()
  for(let m of messages){if(m.uid)known.set('@'+m.name,'<@'+m.uid+'>')
   for(let [id,[name]] of Object.entries(m.roleRefs||{}))known.set('@'+name,'<@&'+id+'>')
   for(let x of m.text.matchAll(/<a?:(\w+):\d+>/g))known.set(':'+x[1],x[0])}
  for(let c of channels)known.set('#'+c.name,'<#'+c.id+'>')
  for(let [name,code] of [...known].filter(([n])=>n.toLowerCase().startsWith(match[1]+match[2].toLowerCase())).slice(0,6))suggest.append(btn(name,()=>{let pos=t.selectionStart;t.setRangeText(code+' ',pos-match[2].length-1,pos,'end');t.focus();suggest.replaceChildren()}))
 })
 t.addEventListener('keydown',e=>{if(e.key==='ArrowUp'&&!t.value&&!mode&&!dmMode){let m=messages.slice().reverse().find(x=>x.mine&&x.text);if(m)start('edit_msg',m)}})
 t.addEventListener('paste',e=>{if(e.clipboardData.files.length){e.preventDefault();queueFiles(e.clipboardData.files)}})
 document.querySelector('main').ondragover=e=>e.preventDefault()
 document.querySelector('main').ondrop=e=>{e.preventDefault();if(e.dataTransfer.files.length)queueFiles(e.dataTransfer.files)}
}
function additions(){
 applySettings();composer()
 let toolbar=el('div','','extraBar')
 toolbar.append(btn('⌕ Rechercher',searchMessages),btn('Épingles',pins),btn('Récent ↓',()=>{$('log').scrollTop=$('log').scrollHeight}),btn('Préférences',dashboardMenu),el('small','','grow'))
 toolbar.lastChild.id='typing';$('log').before(toolbar)
 document.body.append(el('div','','toast'));document.querySelector('.toast').id='toast'
 let grip=el('div','','grip');document.querySelector('aside').append(grip)
 grip.onpointerdown=e=>{grip.setPointerCapture(e.pointerId)}
 grip.onpointermove=e=>{if(grip.hasPointerCapture(e.pointerId)){settings.width=Math.min(410,Math.max(195,e.clientX-74));document.documentElement.style.setProperty('--navWidth',settings.width+'px')}}
 grip.onpointerup=applySettings
 document.addEventListener('keydown',e=>{if(!bot||panel.open||$('modal').open)return
 if(e.ctrlKey&&['k','f'].includes(e.key.toLowerCase())){e.preventDefault();e.key.toLowerCase()==='k'?quick():searchMessages()}})
 $('avatar').onclick=$('name').onclick=()=>$('botSettings').click()
 for(let dialog of document.querySelectorAll('dialog'))dialog.addEventListener('click',e=>{let r=dialog.getBoundingClientRect();if(e.target===dialog&&(e.clientX<r.left||e.clientX>r.right||e.clientY<r.top||e.clientY>r.bottom))dialog.close()})
 setInterval(live,2200)
}
function plusProfile(u,body,type,server,seq){
 if(type==='guild_profile')return
 api('profile_plus',u.id).then(data=>{
  if(seq!==ticket)return
  let box=block(body,'Informations publiques')
  box.append(el('p','Création · '+data.created),el('small',data.flags.join(' · ')||'Aucun indicateur public'))
  if(data.banner&&cdn(data.banner))$('banner').replaceChildren(image(data.banner))
  if(type==='bot_profile'){
   let desc=field(box,'Description de l’application',data.description||'',400)
   submitTo(box,'Enregistrer la description',async()=>(await api('description',desc.value))[0])
   let pres=block(body,'Présence')
   let state=selectField(pres,'Statut',[['En ligne','online'],['Absent','idle'],['Ne pas déranger','dnd'],['Invisible','invisible']])
   let kind=selectField(pres,'Activité',[['Joue à','playing'],['Écoute','listening'],['Regarde','watching'],['Participe','competing']])
   let game=field(pres,'Nom de l’activité','',128)
   submitTo(pres,'Appliquer',async()=>(await api('presence',state.value,kind.value,game.value))[0])
   let invite=block(body,'Invitation personnalisée'),flags=[]
   for(let k of ['read_messages','send_messages','read_message_history','attach_files','embed_links','add_reactions','connect','speak'])flags.push([k,switchField(invite,permissionsFR[k]||k,false)])
   submitTo(invite,'Copier le lien',async()=>{await navigator.clipboard.writeText((await api('invite_url',...flags.filter(x=>x[1].checked).map(x=>x[0])))[0]);return 'Lien copié.'})
   let cmds=block(body,'Commandes globales');submitTo(cmds,'Afficher',async()=>{let list=await api('commands');cmds.append(el('pre',list.join('\n')||'Aucune commande'));return 'Liste actualisée.'})
  }
 }).catch(e=>{if(seq===ticket)$('profileMsg').textContent=e.message})
 if(type==='member'){
  if(!u.bot)submitTo(block(body,'Discussion privée'),'Ouvrir les MP',async()=>{let item=await api('dm_open',u.id);panel.close();inbox();openDM(item)})
  if(u.canKick){
   let box=block(body,'Expulsion'),why=field(box,'Motif','',300)
   submitTo(box,'Expulser',async()=>{if(prompt('Recopie l’ID '+u.id+' pour expulser '+u.display)!==u.id)return 'Annulé.';await api('member_kick',server.id,u.id,u.id,why.value);panel.close()},'danger')
  }
  if(u.voice){
   let box=block(body,'Vocal'),dest=selectField(box,'Action',[['Déconnecter',''],['Couper le micro','mute'],['Rétablir le micro','unmute'],...channels.filter(c=>c.kind==='voice').map(c=>['Déplacer · '+c.name,c.id])])
   submitTo(box,'Appliquer',async()=>{if(!confirm(dest.selectedOptions[0].text+' · '+u.display+' ?'))return 'Annulé.';return (await api('voice_member',server.id,u.id,dest.value))[0]})
  }
 }
}
function extraPages(server,call){
 return [
 ['◈','AutoMod',()=>call('rules'),(box,list,reload)=>{
  if(!list.length)box.append(el('small','Aucune règle.'))
  for(let rule of list){let line=block(box,rule.name);submitTo(line,rule.enabled?'Désactiver':'Activer',async()=>{if(!confirm('Modifier '+rule.name+' ?'))return 'Annulé.';await call('rule_switch',rule.id,rule.enabled?'0':'1');await reload()})}
 },'Administration'],
 ['◎','Informations avancées',()=>call('guild_plus'),(box,d)=>{
  box.append(el('p','Propriétaire · '+d.owner),el('p',d.features.join(' · ')))
  if(d.edit&&d.features.includes('BANNER')){let read=photo(box,'Bannière');submitTo(box,'Enregistrer',async()=>(await call('guild_banner',await read()))[0])}
  let leave=block(box,'Quitter le serveur'),name=field(leave,'Recopie le nom du serveur','',100)
  submitTo(leave,'Quitter définitivement',async()=>{if(name.value!==server.name||!confirm('Le bot quittera '+server.name+'. Continuer ?'))return 'Annulé.';await call('guild_leave',name.value,server.id);panel.close();await home()},'danger')
 }]]
}
function reorder(node,id,op,reload){
 node.draggable=true
 node.ondragstart=e=>{e.stopPropagation();e.dataTransfer.setData('application/x-'+op,id)}
 node.ondragover=e=>{if(e.dataTransfer.types.includes('application/x-'+op))e.preventDefault()}
 node.ondrop=async e=>{e.preventDefault();let source=e.dataTransfer.getData('application/x-'+op);if(!source||source===id)return
 if(!confirm('Appliquer le déplacement sur Discord ?'))return
 try{await api(op,guild.id,source,id);await reload()}catch(err){if(panel.open)$('profileMsg').textContent=err.message;else error(err)}}
}
function moreRoom(c){
 let list=[]
 if(c.manage&&!c.thread)list.push(['Dupliquer le salon',async()=>{let name=prompt('Nom de la copie',c.name+'-copie');if(name)try{await api('clone',guild.id,c.id,name);await refreshChannels(guild)}catch(e){error(e)}}])
 if(c.manage&&c.parent&&!c.thread)list.push(['Synchroniser les permissions',async()=>{if(confirm('Remplacer les dérogations de ce salon par celles de sa catégorie ?'))try{await api('sync_perms',guild.id,c.id);notify('Synchronisé')}catch(e){error(e)}}])
 if(!c.thread&&(c.type==='forum'||c.kind==='text')){
  list.push(['Fils archivés',async()=>{try{let rows=await api('threads',guild.id,c.id);showInfo('Fils archivés',rows.length?rows.map(t=>btn(t.name,()=>{$('modal').close();openChannel({...t,kind:'text',thread:true,topic:c.name},true)})):[el('p','Aucun fil public archivé.')])}catch(e){error(e)}}])
  list.push([c.type==='forum'?'Créer une publication':'Créer un fil',()=>{let fields=el('div'),name=field(fields,'Titre','',100),body=c.type==='forum'?field(fields,'Message','',2000):null
  dialog('Nouveau fil',[fields],async()=>{let result=await api('post',guild.id,c.id,name.value,body?.value||'');await refreshChannels(guild);return result})}])
 }
 return list
}
additions()
