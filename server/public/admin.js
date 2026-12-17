(() => {
  'use strict';
  const $ = (s) => document.querySelector(s);
  const state = { lang: 'ar', csrf: null, batchCodes: [] };
  const copy = {
    ar: { secure:'جلسة آمنة', logout:'تسجيل الخروج', adminConsole:'BRQ · مركز الإدارة', welcomeTitle:'إدارة التراخيص،<br>بوضوح وأمان.', welcomeText:'سجّل الدخول باستخدام حساب الإدارة المصرّح به للوصول إلى لوحة BRQ.', login:'المتابعة إلى تسجيل الدخول', loginNote:'سيتم نقلك إلى موفر تسجيل الدخول المعتمد. لا تدخل بياناتك إلا على صفحة تسجيل الدخول الرسمية.', dashboardTitle:'لوحة الإدارة', dashboardSub:'نظرة عامة على التراخيص وحالة النظام.', connected:'متصل', overviewKicker:'نظرة عامة', overviewTitle:'مؤشرات النظام', refresh:'تحديث', statTotal:'إجمالي التراخيص', statActive:'نشطة', statDisabled:'معطّلة', statUnassigned:'غير مرتبطة', licenseCount:'ترخيص', loading:'جارٍ تحميل البيانات', createKicker:'إصدار', createTitle:'إنشاء دفعة تراخيص', createText:'أنشئ مجموعة جديدة من رموز التفعيل للاستخدام مرة واحدة.', countLabel:'عدد التراخيص', generate:'إنشاء الدفعة', countHint:'من 1 إلى 500 ترخيصًا في الدفعة.', oneTimeWarning:'تظهر الرموز مرة واحدة فقط. تُحفظ في ذاكرة هذه الصفحة مؤقتًا ويبدأ تنزيل CSV محليًا فور الإنشاء. انسخها واحفظها بأمان؛ لن نعرض سجلًا للرموز السابقة.', batchReady:'الدفعة جاهزة', clear:'مسح الرموز', batchMemory:'الرموز موجودة في ذاكرة الصفحة فقط.', downloadAgain:'تنزيل CSV مجددًا', exportKicker:'تصدير', exportTitle:'ملف التراخيص', exportText:'نزّل ملف CSV المتاح من الخادم.', downloadCsv:'تنزيل CSV الحالي', exportHint:'يُطلب الملف مباشرةً من الخادم باستخدام جلسة الدخول.', licensesKicker:'إدارة', licensesTitle:'التراخيص', colId:'المعرّف', colStatus:'الحالة', colDevice:'الجهاز', colActions:'الإجراءات', noCodesNote:'لا تعرض هذه القائمة رموز التفعيل أو سجلًا تاريخيًا لها.', footer:'لوحة إدارة خاصة · لا تشارك رابط هذه الصفحة', overviewFail:'تعذّر تحميل مؤشرات لوحة المعلومات من /admin/api/overview. قد لا يكون المسار متاحًا بعد؛ أرقام المؤشرات غير متوفرة.', licensesFail:'تعذّر تحميل قائمة التراخيص.', requestFail:'تعذّر إكمال الطلب. حاول مرة أخرى.', active:'نشط', disabled:'معطّل', unknown:'غير معروف', unassigned:'غير مرتبط', deviceBound:'مرتبط', disable:'تعطيل', enable:'تفعيل', reset:'إعادة ضبط الجهاز', resetConfirm:'هل تريد مسح ربط الجهاز لهذا الترخيص؟', logoutFail:'تعذّر تسجيل الخروج.', batchFail:'تعذّر إنشاء الدفعة. لم تُحفظ الرموز.', batchCount:'تم إنشاء {n} ترخيصًا. احفظ ملف CSV بأمان الآن.', toastCleared:'تم مسح الرموز من الذاكرة.', langName:'EN' },
    en: { secure:'Secure session', logout:'Sign out', adminConsole:'BRQ · ADMIN CONSOLE', welcomeTitle:'Licenses, managed<br>with clarity and care.', welcomeText:'Sign in with an authorized administrator account to access the BRQ dashboard.', login:'Continue to sign in', loginNote:'You will be redirected to the approved sign-in provider. Enter credentials only on its official sign-in page.', dashboardTitle:'Admin dashboard', dashboardSub:'An overview of licenses and system status.', connected:'Connected', overviewKicker:'OVERVIEW', overviewTitle:'System metrics', refresh:'Refresh', statTotal:'Total licenses', statActive:'Active', statDisabled:'Disabled', statUnassigned:'Unassigned', licenseCount:'licenses', loading:'Loading data', createKicker:'ISSUE', createTitle:'Create a license batch', createText:'Create a new set of one-time activation codes.', countLabel:'Number of licenses', generate:'Create batch', countHint:'Between 1 and 500 licenses per batch.', oneTimeWarning:'Codes are shown only once. They remain temporarily in this page’s memory and a local CSV download starts immediately after creation. Save them securely; no historical code log is shown.', batchReady:'Batch ready', clear:'Clear codes', batchMemory:'Codes are only in this page’s memory.', downloadAgain:'Download CSV again', exportKicker:'EXPORT', exportTitle:'License file', exportText:'Download the current CSV file from the server.', downloadCsv:'Download current CSV', exportHint:'Requested directly from the server using your signed-in session.', licensesKicker:'MANAGE', licensesTitle:'Licenses', colId:'ID', colStatus:'Status', colDevice:'Device', colActions:'Actions', noCodesNote:'This list never displays activation codes or a historical code log.', footer:'Private admin console · Do not share this page URL', overviewFail:'Could not load dashboard metrics from /admin/api/overview. The endpoint may not be available yet; metric values are unavailable.', licensesFail:'Could not load the license list.', requestFail:'The request failed. Please try again.', active:'Active', disabled:'Disabled', unknown:'Unknown', unassigned:'Unassigned', deviceBound:'Bound', disable:'Disable', enable:'Enable', reset:'Reset device', resetConfirm:'Clear the device binding for this license?', logoutFail:'Could not sign out.', batchFail:'Batch creation failed. Codes were not saved.', batchCount:'Created {n} licenses. Save the CSV securely now.', toastCleared:'Codes cleared from memory.', langName:'عربي' }
  };
  const t = (k) => copy[state.lang][k] || k;
  function setLanguage(lang) {
    state.lang = lang; document.documentElement.lang = lang; document.documentElement.dir = lang === 'ar' ? 'rtl' : 'ltr';
    document.querySelectorAll('[data-i18n]').forEach(el => { const key = el.dataset.i18n; if (key === 'welcomeTitle') el.innerHTML = t(key); else el.textContent = t(key); });
    $('#langToggle').textContent = t('langName');
    if (!$('#dashboard').classList.contains('hidden') && state.rows) renderRows(state.rows);
  }
  function toast(message) { const el = $('#toast'); el.textContent = message; el.classList.remove('hidden'); clearTimeout(toast.timer); toast.timer = setTimeout(() => el.classList.add('hidden'), 3200); }
  async function request(url, options = {}) {
    const headers = new Headers(options.headers || {}); if (options.body && !headers.has('Content-Type')) headers.set('Content-Type','application/json');
    if (options.method && !['GET','HEAD'].includes(options.method.toUpperCase()) && state.csrf) headers.set('X-CSRF-Token',state.csrf);
    const res = await fetch(url,{...options,headers,credentials:'same-origin',cache:'no-store'});
    if (!res.ok) { let msg=''; try { const data=await res.json(); msg=data.error || ''; } catch {} const err=new Error(msg || `${res.status} ${res.statusText}`); err.status=res.status; throw err; }
    if (res.status===204) return null; const type=res.headers.get('content-type')||''; return type.includes('json') ? res.json() : res.text();
  }
  function showSignedOut() { $('#signedOut').classList.remove('hidden'); $('#dashboard').classList.add('hidden'); $('#logoutBtn').classList.add('hidden'); }
  function showDashboard(session) { $('#signedOut').classList.add('hidden'); $('#dashboard').classList.remove('hidden'); $('#logoutBtn').classList.remove('hidden'); if(session.email) $('#greeting').textContent = `${t('dashboardSub')} · ${session.email}`; }
  function pick(data, names) { for (const name of names) { if(data && data[name] != null && Number.isFinite(Number(data[name]))) return Number(data[name]); } return null; }
  async function loadOverview() {
    const error=$('#overviewError'); error.classList.add('hidden'); ['#statTotal','#statActive','#statDisabled','#statUnassigned'].forEach(sel=>$(sel).textContent='—');
    try {
      const d=await request('/admin/api/overview'); const src=d?.overview || d?.stats || d;
      const vals=[pick(src,['total','totalLicenses','licensesTotal','total_licenses','count']),pick(src,['active','activeLicenses','licensesActive','active_licenses']),pick(src,['disabled','disabledLicenses','licensesDisabled','disabled_licenses']),pick(src,['unassigned','unassignedLicenses','unbound','unboundLicenses','unassigned_licenses'])];
      if(vals.every(v=>v===null)) throw new Error('unrecognized_overview');
      ['#statTotal','#statActive','#statDisabled','#statUnassigned'].forEach((sel,i)=>$(sel).textContent=vals[i]===null?'—':vals[i].toLocaleString(state.lang==='ar'?'ar':'en'));
    } catch { error.textContent=t('overviewFail'); error.classList.remove('hidden'); }
  }
  function renderRows(rows) {
    const body=$('#licenseRows'); body.replaceChildren(); $('#licenseCount').textContent=String(rows.length);
    if (!rows.length) { const tr=document.createElement('tr'),td=document.createElement('td');td.colSpan=4;td.className='empty-cell';td.textContent='—';tr.append(td);body.append(tr);return; }
    for (const row of rows) {
      const tr=document.createElement('tr'), id=String(row.id ?? row.license_id ?? '—'), status=String(row.status||'unknown').toLowerCase(), bound=Boolean(row.device_hash || row.deviceHash);
      let td=document.createElement('td');td.className='id-cell';td.textContent=id;tr.append(td);
      td=document.createElement('td');const pill=document.createElement('span');pill.className='status-pill'+(status==='disabled'?' disabled-status':'');const dot=document.createElement('i');pill.append(dot,document.createTextNode(status==='disabled'?t('disabled'):status==='active'?t('active'):status));td.append(pill);tr.append(td);
      td=document.createElement('td');td.textContent=bound?t('deviceBound'):t('unassigned');tr.append(td);
      td=document.createElement('td');const group=document.createElement('div');group.className='action-group';
      const action=(label,method,path,confirmText)=>{const b=document.createElement('button');b.className='action-btn';b.type='button';b.textContent=label;b.addEventListener('click',async()=>{if(confirmText&&!window.confirm(confirmText))return;b.disabled=true;try{await request(path,{method});await loadLicenses();await loadOverview();toast(t('refresh'));}catch{toast(t('requestFail'));b.disabled=false;}});group.append(b);};
      if(status==='disabled') action(t('enable'),'PATCH',`/admin/api/licenses/${encodeURIComponent(id)}/enable`); else action(t('disable'),'PATCH',`/admin/api/licenses/${encodeURIComponent(id)}/disable`);
      action(t('reset'),'POST',`/admin/api/licenses/${encodeURIComponent(id)}/reset`,t('resetConfirm'));td.append(group);tr.append(td);body.append(tr);
    }
  }
  async function loadLicenses() {
    const err=$('#licensesError');err.classList.add('hidden');$('#licenseRows').replaceChildren();
    try { const data=await request('/admin/api/licenses');state.rows=Array.isArray(data)?data:(Array.isArray(data?.licenses)?data.licenses:[]);renderRows(state.rows); }
    catch { err.textContent=t('licensesFail');err.classList.remove('hidden');const tr=document.createElement('tr'),td=document.createElement('td');td.colSpan=4;td.className='empty-cell';td.textContent=t('licensesFail');tr.append(td);$('#licenseRows').append(tr); }
  }
  function downloadBatch() {
    if(!state.batchCodes.length)return;
    const esc = s => `"${String(s).replaceAll('"','""')}"`;
    const csv='code\r\n'+state.batchCodes.map(esc).join('\r\n'); const blob=new Blob(['\ufeff'+csv],{type:'text/csv;charset=utf-8'});const url=URL.createObjectURL(blob);const a=document.createElement('a');a.href=url;a.download=`brq-license-batch-${new Date().toISOString().slice(0,10)}.csv`;document.body.append(a);a.click();a.remove();setTimeout(()=>URL.revokeObjectURL(url),1000);
  }
  function clearBatch() { state.batchCodes=[];$('#codeList').replaceChildren();$('#batchResult').classList.add('hidden');toast(t('toastCleared')); }
  $('#langToggle').addEventListener('click',()=>setLanguage(state.lang==='ar'?'en':'ar'));
  $('#refreshBtn').addEventListener('click',()=>{loadOverview();loadLicenses();});
  $('#batchForm').addEventListener('submit',async e=>{e.preventDefault();const count=Number($('#batchCount').value);if(!Number.isInteger(count)||count<1||count>500)return;const btn=$('#createBtn');btn.disabled=true;clearBatch();try{const result=await request('/admin/api/licenses/batch',{method:'POST',body:JSON.stringify({count})});const codes=Array.isArray(result?.codes)?result.codes:[];if(!codes.length)throw new Error('No codes returned');state.batchCodes=codes.slice();const list=$('#codeList');for(const code of state.batchCodes){const item=document.createElement('div');item.className='code-item';item.textContent=String(code);list.append(item);}$('#batchResult').classList.remove('hidden');downloadBatch();$('#notice').textContent=t('batchCount').replace('{n}',String(codes.length));$('#notice').classList.remove('hidden');await loadLicenses();await loadOverview();}catch{toast(t('batchFail'));}finally{btn.disabled=false;}});
  $('#downloadBatchBtn').addEventListener('click',downloadBatch);$('#clearBatchBtn').addEventListener('click',clearBatch);
  $('#logoutBtn').addEventListener('click',async()=>{const b=$('#logoutBtn');b.disabled=true;try{await request('/admin/api/logout',{method:'POST'});state.csrf=null;state.batchCodes=[];showSignedOut();}catch{toast(t('logoutFail'));b.disabled=false;}});
  (async()=>{setLanguage('ar');try{const session=await request('/admin/api/session');if(!session||!session.csrfToken)throw new Error('invalid_session');state.csrf=session.csrfToken;showDashboard(session);await Promise.all([loadOverview(),loadLicenses()]);}catch{showSignedOut();}})();
})();
