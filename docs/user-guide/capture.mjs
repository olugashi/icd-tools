// Builds the example project of the guide in the running program, and takes the pictures in images/.
// Needs Playwright with Chromium. Start the program with a new settings file (PROTO_ICD_SETTINGS), so that no
// earlier projects are shown, and with a free port. The work folder must exist and be empty. Then run:
//   node docs/user-guide/capture.mjs http://127.0.0.1:8154 /ICD
import { createRequire } from 'node:module';
import { fileURLToPath } from 'node:url';

const { chromium } = createRequire(import.meta.url)('playwright');
const [U, WORK] = process.argv.slice(2);
if (!U || !WORK) {
  throw new Error('Usage: node capture.mjs <address of the program> <empty work folder>');
}
const I = fileURLToPath(new URL('images/', import.meta.url));

(async()=>{const b=await chromium.launch();const p=await b.newPage({viewport:{width:1440,height:800},deviceScaleFactor:2});p.setDefaultTimeout(3000);await p.addInitScript(()=>{localStorage.setItem('icd-tools.width.start','200');localStorage.setItem('icd-tools.width.end','270')});
let last='';const step=s=>{last=s};
const L=(t)=>p.getByLabel(t,{exact:true});const B=(t)=>p.getByRole('button',{name:t,exact:true});
// The dialog first shows the home folder. A path that is typed earlier would be mixed with it.
const chooseFolder=async()=>{await B('Choose folder').click();await p.locator('dialog[open] button.primary:enabled',{hasText:'Use this folder'}).waitFor()};
// red numbers and frames on top of the page
const mark=async(list,above=false)=>{for(let i=0;i<list.length;i++){const l=Array.isArray(list[i])?list[i][0]:list[i];const n=Array.isArray(list[i])?list[i][1]:i+1;const r=await l.first().boundingBox();
 await p.evaluate(([r,n,above])=>{const host=[...document.querySelectorAll('dialog[open]')].at(-1)||document.body;const base=host.tagName==='DIALOG'?host.getBoundingClientRect():{left:0,top:0};
 const f=document.createElement('div');f.className='gm';f.style.cssText=`position:fixed;left:${r.x-3}px;top:${r.y-3}px;width:${r.width+6}px;height:${r.height+6}px;border:2.5px solid #d6249f;border-radius:6px;z-index:9998;pointer-events:none`;
 const c=document.createElement('div');c.className='gm';c.textContent=n;c.style.cssText=`position:fixed;left:${above?(n===1?r.x-26:r.x+r.width/2-12):Math.min(innerWidth-26,r.x+r.width-9)}px;top:${above?(n===1?r.y+4:r.y-29):Math.max(2,r.y-13)}px;width:24px;height:24px;border-radius:50%;background:#d6249f;color:#fff;font:700 14px/24px sans-serif;text-align:center;z-index:9999;pointer-events:none`;
 host.append(f,c)},[r,n,above]);}};
const unmark=()=>p.evaluate(()=>document.querySelectorAll('.gm').forEach(e=>e.remove()));
const shot=async(n,clip)=>{await p.waitForTimeout(250);await p.screenshot({path:I+n+'.png',clip});await unmark()};
const box=async(l,pad=14)=>{const r=await l.first().boundingBox();const x=Math.max(0,r.x-pad),y=Math.max(0,r.y-pad);return{x,y,width:Math.min(1440-x,r.width+2*pad),height:Math.min(800-y,r.height+2*pad)}};
const dlg=()=>box(p.locator('dialog[open]').last(),18);
const add=async(mod,kind,name,desc)=>{step('add '+name);await p.locator('.node.module',{hasText:mod}).click();await B('Add '+kind).click();await L('Name').fill(name);await p.keyboard.press('Tab');if(desc){await p.locator('article textarea').first().fill(desc);await p.keyboard.press('Tab')}};
const field=async(i,f)=>{step('field '+f.name);await B('Add field').click();await L(`Name, row ${i}`).fill(f.name);await L(`Type, row ${i}`).fill(f.type);await p.keyboard.press('Tab');
 if(f.rep)await L(`Repetition, row ${i}`).selectOption({label:f.rep});for(const [k,c] of [['unit','Unit'],['min','Min'],['max','Max'],['d','Description']])if(f[k]!==undefined){await L(`${c}, row ${i}`).fill(String(f[k]));await p.keyboard.press('Tab')}};
try{
await p.goto(U);await p.getByText('Open the folder of a project').waitFor();
await mark([B('Open project'),B('New project'),B('Choose projects folder')]);await shot('01-start',{x:160,y:0,width:1120,height:330});
step('new project');await B('New project').click();await L('Project name').fill('Weather Station');
await chooseFolder();await L('Path').fill(WORK);await B('Go').click();await p.waitForTimeout(300);await B('New folder').click();await L('Name of the new folder').fill('weather');
await mark([L('Path'),L('Name of the new folder'),p.locator('dialog[open]').last().getByRole('button',{name:'Create',exact:true}),B('Use this folder')]);await shot('03-folder',await dlg());
await p.keyboard.press('Enter');await p.waitForTimeout(500);await B('Use this folder').click();await p.waitForTimeout(300);
await mark([L('Project name'),B('Choose folder'),B('Create')]);await shot('02-new-project',await dlg());
await B('Create').click();await B('Add module').waitFor();
step('module');await B('Add module').click();await p.locator('dialog input').fill('common');await mark([p.locator('dialog input'),p.locator('dialog .dialog-actions .primary')]);await shot('04-new-module',await dlg());
await p.locator('dialog .dialog-actions .primary').click();await L('Package').waitFor();
await L('Owner').fill('System team');await p.keyboard.press('Tab');await p.locator('article textarea').first().fill('Types that every other module uses.');await p.keyboard.press('Tab');
await mark([p.locator('.adders'),L('Module name'),L('Package'),L('Owner'),p.locator('article textarea').first()]);await shot('05-module',{x:0,y:0,width:1196,height:480});
await add('common','structure','Location','Place on the earth, WGS 84.');
await field(1,{name:'latitude',type:'double',unit:'deg',min:-90,max:90,d:'North is positive.'});await field(2,{name:'longitude',type:'double',unit:'deg',min:-180,max:180,d:'East is positive.'});
await L('Name, row 1').focus();await mark([L('Name'),p.locator('.kind-choice'),p.locator('.grid'),B('Add field')]);await shot('06-structure',{x:204,y:48,width:958,height:560});
await add('common','structure','Header','The start of every message.');await field(1,{name:'sender',type:'string',d:'Name of the program that sent the message.'});await field(2,{name:'sent_at',type:'google.protobuf.Timestamp',d:'Time of sending, UTC.'});
step('module2');await B('Add module').click();await p.locator('dialog input').fill('weather');await p.locator('dialog .dialog-actions .primary').click();await p.waitForTimeout(300);
await add('weather','enum','WeatherState','General state of the weather.');
await p.waitForTimeout(500);
step('enum');for(const [i,v] of [['SUNNY','No clouds.'],['RAIN','Rain of any strength.'],['STORM','Wind above 25 m/s.']].entries()){await B('Add value').click();await p.waitForTimeout(200);await p.keyboard.type(v[0]);await p.keyboard.press('Tab');await p.keyboard.type(v[1]);await p.keyboard.press('Tab');await p.waitForTimeout(250)}
await p.waitForTimeout(400);await mark([p.locator('.enum-grid th.number'),p.locator('.enum-grid th.name'),p.locator('.enum-grid th.comment')],true);await shot('07-enum',{x:204,y:48,width:958,height:560});
await add('weather','structure','WindSample','One measurement of the wind.');await field(1,{name:'speed',type:'float',unit:'m/s',min:0,max:100});await field(2,{name:'direction',type:'float',unit:'deg',min:0,max:360,d:'0 is north.'});
await add('weather','message','WeatherReport','Current weather at one station.');
await L('Sent by').fill('weather_station');await L('Received by').fill('display');await L('Messages per second').fill('1');await L('Exchange').fill('icd.weather');await L('Routing key').fill('weather.report');await p.keyboard.press('Tab');
await mark([L('Name'),p.locator('.kind-choice'),L('Sent by'),L('Received by'),L('Messages per second'),L('Exchange'),L('Routing key')]);await shot('08-message',{x:204,y:48,width:958,height:420});
step('typelist');await B('Add field').click();await p.evaluate(()=>{document.querySelector('.content').scrollTop=170});await L('Name, row 1').fill('header');await L('Type, row 1').click();await p.keyboard.press('Control+A');await p.keyboard.type('head');await p.waitForTimeout(300);
await mark([L('Type, row 1'),p.locator('.type-sources'),p.locator('.type-option').first()]);{const r=await box(p.locator('.type-popup'),0);await shot('09-type-list',{x:204,y:Math.max(0,r.y-130),width:958,height:Math.min(800-Math.max(0,r.y-130),r.height+150)})}
await p.keyboard.press('ArrowDown');await p.keyboard.press('Enter');await p.keyboard.press('Tab');await L('Description, row 1').fill('Who sent it, and when.');await p.keyboard.press('Tab');
await field(2,{name:'location',type:'common.v1.Location',d:'Place of the station.'});
await field(3,{name:'temperature',type:'double',unit:'degC',min:-60,max:60});
await field(4,{name:'state',type:'WeatherState'});
await field(5,{name:'visibility',type:'uint32',rep:'Optional',unit:'m',d:'Empty if the sensor is missing.'});
await field(6,{name:'hourly_rain',type:'float',rep:'List',unit:'mm',min:0,d:'One number per hour, oldest first.'});
await field(7,{name:'wind_samples',type:'WindSample',rep:'List',d:'Up to 60, oldest first.'});
await field(8,{name:'battery_levels',type:'uint32',rep:'Map',unit:'%',min:0,max:100,d:'Key: name of the battery.'});
await p.waitForTimeout(500);
step('table');await L('Repetition, row 8').focus();await p.locator('.grid').scrollIntoViewIfNeeded();await p.evaluate(()=>{document.querySelector('.content').scrollTop=0});await p.waitForTimeout(100);
const y0=(await p.locator('.grid').boundingBox()).y;await p.evaluate(d=>{document.querySelector('.content').scrollTop=d},y0-120);
await mark(['number','name','type','cardinality','unit','min','max','comment','actions'].map(c=>p.locator('.grid th.'+c)),true);await shot('10-fields',{x:204,y:70,width:958,height:370});
{const r=await p.locator('.details').boundingBox();await mark([p.locator('.details label:has(select)')]);await shot('11-map-key',{x:204,y:r.y-10,width:700,height:Math.min(790-r.y,r.height+20)})}
step('type tab');await p.evaluate(()=>{document.querySelector('.content').scrollTop=0});
await p.evaluate(d=>{document.querySelector('.content').scrollTop=d},y0-120);await L('Type, row 7').dblclick();await p.waitForTimeout(200);await mark([L('Type, row 7'),p.getByRole('tab',{name:'Type',exact:true}),B('Open WindSample')]);await shot('12-inside',{x:204,y:36,width:1236,height:390});
step('command');await add('weather','message','StationCommand','Tells the station what to do. Only one action at a time.');
await L('Sent by').fill('display');await L('Received by').fill('weather_station');await L('Exchange').fill('icd.weather');await L('Routing key').fill('station.command');await p.keyboard.press('Tab');
await field(1,{name:'header',type:'common.v1.Header'});await field(2,{name:'restart',type:'bool',d:'Start again.'});await field(3,{name:'set_interval',type:'uint32',unit:'s',min:1,max:3600,d:'New time between reports.'});
for(const r of [2,3]){await L(`Name, row ${r}`).focus();await p.getByLabel('Choice group').fill('action');await p.keyboard.press('Tab');await p.waitForTimeout(300)}
await L('Name, row 3').focus();{await p.evaluate(()=>{document.querySelector('.content').scrollTop=0});const y=(await p.locator('.grid').boundingBox()).y;await p.evaluate(d=>{document.querySelector('.content').scrollTop=d},y-90);await mark([L('Name, row 3'),p.getByLabel('Choice group')]);const r=await p.locator('.details').boundingBox();await shot('13-choice',{x:204,y:60,width:958,height:Math.min(735,r.y+r.height-50)})}
step('preview');await p.getByRole('tab',{name:'Preview'}).click();await p.evaluate(()=>{const s=document.querySelector('.side');s.scrollTop=0});await p.locator('.tree').getByText('WeatherReport').click();await p.evaluate(()=>{document.querySelector('.content').scrollTop=0});
await mark([p.locator('.tree input[type=search]'),p.locator('.tree .kinds'),p.locator('.module-row').first(),B('Add module'),p.locator('.save-state'),B('Undo'),B('Save'),B('Export code'),p.locator('.tabs')]);
await shot('14-tour');
step('problem');await p.locator('.tree').getByText('WindSample').click();await B('Add field').click();await L('Name, row 3').fill('wind gust');await p.keyboard.press('Tab');await p.waitForTimeout(500);await p.getByRole('tab',{name:/Problems/}).click();
await mark([p.locator('.grid .row-issues'),p.getByRole('tab',{name:/Problems/}),p.locator('#side-panel .issue-list li').first()]);await shot('15-problem',{x:204,y:36,width:1236,height:500});
await L('Delete row 3').click();await p.waitForTimeout(500);
step('publish');await p.getByRole('tab',{name:/Changes/}).click();await p.waitForTimeout(300);await mark([p.getByRole('tab',{name:/Changes/}),L('New version'),B('Save and publish')]);await shot('16-publish',{x:1160,y:36,width:280,height:400});
await B('Save and publish').click();await p.getByText('The documents of version').waitFor({timeout:40000});
step('export');await B('Export code').click();await p.waitForTimeout(400);await chooseFolder();await L('Path').fill(WORK);await B('Go').click();await p.waitForTimeout(300);await B('New folder').click();await L('Name of the new folder').fill('code');await p.keyboard.press('Enter');await p.waitForTimeout(400);await B('Use this folder').click();await p.waitForTimeout(300);
await mark([p.locator('dialog label.check').first(),B('Choose folder'),B('Export')]);await shot('18-export',await dlg());await B('Export').click();await p.waitForTimeout(1200);await B('Close').click();
step('breaking');await p.locator('.tree').getByText('WindSample').click();await L('Delete row 2').click();await p.waitForTimeout(600);await shot('20-breaking',{x:1160,y:36,width:280,height:420});await p.locator('.retired').scrollIntoViewIfNeeded();await mark([p.locator('.retired')]);await shot('21-retired',await box(p.locator('.retired'),26));await B('Undo').click();
step('home');await p.waitForTimeout(400);await p.getByText('← Projects').click();await p.waitForTimeout(500);
console.log('ok')}catch(e){console.log('at',last,e.message.slice(0,600));process.exitCode=1}
await b.close()})();
