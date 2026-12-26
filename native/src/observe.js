(()=>{
    const main=document.querySelector('#b_results,#search,[data-testid="mainline"]')||document.querySelector('main,article')||document.body;
    let a=document.querySelectorAll('#b_results li.b_algo h2 a,#search a:has(h3),a.result__a,a[data-testid="result-title-a"]');
    if(!a.length)a=document.querySelectorAll('h2 a,h3 a,article a');
    if(!a.length)a=main.querySelectorAll('a[href]');
    const links=[],labels=[];
    for(const el of a){if(links.length>=18)break;const t=(el.textContent||'').trim();if(!t||typeof el.href!=='string'||el.href.length>1500)continue;links.push(el.href);labels.push(t.slice(0,90));}
    return {text:(main.innerText||'').slice(0,4500),links,labels};
   })()