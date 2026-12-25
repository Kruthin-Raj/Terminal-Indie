// The programs that run on the graphics card. World units are the same as everywhere else: 4 units = 1 tile, y points down.
public static class Shaders
{
    // What each quality level leaves out: scenery layers, detail of the rock and clouds, and care taken with shadows.
    public static string At(int quality, string source)
    {
        string d = quality <= 1 ? "#define LAYERS 2\n#define DETAIL 0\n#define STEPS 18\n" : quality == 2 ? "#define LAYERS 3\n#define DETAIL 1\n#define STEPS 30\n" : "#define LAYERS 4\n#define DETAIL 2\n#define STEPS 44\n";
        int cut = source.IndexOf('\n') + 1; return source.Substring(0, cut) + d + source.Substring(cut);
    }

    public const string FullVertex = @"#version 330
layout(location=0) in vec2 a; out vec2 uv;
void main(){ gl_Position=vec4(a,0.,1.); uv=vec2(a.x*.5+.5,.5-a.y*.5); }";

    const string Common = @"#version 330
uniform vec4 uCam;     // top-left corner of the view, size of the view
uniform vec4 uTime;    // seconds, calm (0 or 1), scenery, units per pixel
uniform vec4 uScroll;  // scenery x, scenery lift, ceiling lift, 1 = backdrop without a level
uniform vec4 uMap;     // level size, open sky, ground texture off
uniform vec4 uAmb,uDawn,uSkyTop,uSkyBot,uFar,uNear,uRock,uDeep,uAccent,uSun;
uniform sampler2D tNoise,tSdf,tLight,tDir;
float h1(float n){ return fract(sin(n*127.1+3.7)*43758.5453); }
vec2 h22(vec2 p){ vec3 q=fract(vec3(p.xyx)*vec3(.1031,.1030,.0973)); q+=dot(q,q.yzx+33.33); return fract((q.xx+q.yz)*q.zy); }
float cell(ivec2 i){ return texelFetch(tNoise,i&255,0).r; }
float noise(vec2 p){ vec2 q=floor(p),f=p-q; f=f*f*(3.-2.*f); ivec2 i=ivec2(q); return mix(mix(cell(i),cell(i+ivec2(1,0)),f.x),mix(cell(i+ivec2(0,1)),cell(i+ivec2(1,1)),f.x),f.y); } // blended by hand: the card's own blending is too coarse for smooth outlines
#if DETAIL > 1
float fbm(vec2 p){ return noise(p)*.5+noise(p*2.03+17.)*.26+noise(p*4.1+41.)*.15+noise(p*8.2+7.)*.09; }
#else
float fbm(vec2 p){ return noise(p)*.62+noise(p*2.6+17.)*.38; }
#endif
float n1(float x,float s){ float q=floor(x),f=x-q; f=f*f*(3.-2.*f); int i=int(q),j=int(s*13.7)+7; return mix(cell(ivec2(i,j)),cell(ivec2(i+1,j)),f); }
float sdf(vec2 p){ return textureLod(tSdf,p/uMap.xy,0.).r; }   // distance into rock; negative in open air
vec2 suv(vec2 p){ vec2 q=(p-uCam.xy)/uCam.zw; return vec2(q.x,1.-q.y); }
float dayAt(vec2 p){ return max(uSun.w,uDawn.z>0.?smoothstep(0.,40.,uDawn.z-distance(p,uDawn.xy)):0.); }
vec3 lightAt(vec2 p){ return textureLod(tLight,suv(p),0.).rgb*(1.-.78*dayAt(p)); }
vec3 ambient(vec2 p,float k){
  vec3 a=uAmb.rgb*k; if(uDawn.z>0.){ float d=uDawn.z-distance(p,uDawn.xy); a=mix(a,vec3(1.,.95,.87),smoothstep(0.,40.,d)); a+=vec3(1.,.72,.38)*(d>0.?exp(-d*.13):exp(d*.5))*.9*uDawn.w; }
  return a; }
";

    // ---- light: one quad per lamp, walking a ray from the lamp to the pixel ------------------------------
    public const string LightVertex = @"#version 330
layout(location=0) in vec2 a; layout(location=1) in vec4 c; layout(location=2) in vec3 k; uniform vec4 uCam; out vec2 p; flat out vec4 L; flat out vec3 C;
void main(){ p=a; L=c; C=k; vec2 q=(a-uCam.xy)/uCam.zw; gl_Position=vec4(q.x*2.-1.,1.-q.y*2.,0.,1.); }";
    public const string LightFragment = Common + @"
in vec2 p; flat in vec4 L; flat in vec3 C; layout(location=0) out vec4 o; layout(location=1) out vec4 dirOut;
void main(){
  vec2 d=p-L.xy; float r=length(d); if(r>=L.z) discard; float f=1.-r/L.z; f=f*f*(1.4-.4*f)*1.25;
  if(L.w>.5 && r>.01){
    vec2 dir=d/r; float t=0.,pen=0.,te=0.; bool rock=false;
    for(int i=0;i<STEPS;i++){ if(t>=r) break; float s=sdf(L.xy+dir*t);
      if(s>-.04){ if(!rock){ rock=true; te=t; } t+=max(.5,s*.8); } else { if(rock){ rock=false; pen+=t-te; } t+=max(-s,.3); }
      if(rock && pen+t-te>9.) break; }
    if(rock) pen+=min(t,r)-te; f*=mix(.05,1.,max(0.,1.-pen*.135));
  }
  float lum=dot(C,vec3(.35,.45,.2))*f; o=vec4(C*f,1.); dirOut=vec4(-d/max(r,.5)*lum,lum,1.); }";

    // ---- scenery and rock --------------------------------------------------------------------------------
    public const string GroundFragment = Common + @"
in vec2 uv; out vec4 o; float px; float win;
float cones(float x,float w,float s){ float c=floor(x/w),b=0.; for(float k=-1.;k<=1.;k++){ float id=c+k,h=h1(id*2.3+s),cx=(id+.3+.4*h1(id+s))*w,r=w*(.32+.38*h1(id*1.7+s)); b=max(b,h*h*pow(clamp(1.-abs(x-cx)/r,0.,1.),1.6)); } return b; }
// how far inside a scenery layer a point is; up = height above the bottom, dn = depth below the top
float shape(int sc,float i,float x,float up,float dn){
  float s=i*7.3+float(sc)*3.1, d=-99.; win=0.; if(sc==0||sc==5){ x+=(noise(vec2(x*.16+s,up*.10))-.5)*7.+(noise(vec2(x*.5,up*.33+s))-.5)*1.8; }
  if(sc==0){ d=8.+n1(x*.035,s)*20.+cones(x,19.-2.*i,s)*52.-up; d=max(d,5.+n1(x*.04,s+2.)*15.+cones(x+7.,17.-i,s+4.)*48.-dn); }
  else if(sc==1){ d=max(6.+n1(x*.05,s)*14.-up,8.+n1(x*.06,s+2.)*16.+n1(x*.4,s)*4.-dn); float w=34.-4.*i,c=floor(x/w);
    for(float k=-1.;k<=1.;k++){ float id=c+k,cx=(id+.25+.5*h1(id+s))*w+sin(up*.05+id*2.1)*4.5+sin(up*.021+id)*7.; float wd=1.6+h1(id*3.1+s)*4.+i*.5+9.*exp(-up*.085)+7.*exp(-dn*.1); d=max(d,wd-abs(x-cx)); } }
  else if(sc==2){ float P=26.+12.*i,id=floor(x/P),u=x-(id+.5)*P,top=40.+9.*i,r=P*.36; bool ruin=h1(id*1.3+s)<.25;
    float wall=ruin?12.+n1(x*.2,s)*18.:top+9.+3.*step(.5,fract(x/5.)); float hole=up<top-r?r-abs(u):r-length(vec2(u,up-top+r)); d=max(min(wall-up,-hole),7.+n1(x*.07,s)*6.-up); }
  else if(sc==3){ float m=0.,a=1.,f=.012+.004*i; for(int k=0;k<4;k++){ m+=(1.-abs(2.*n1(x*f,s+float(k)*3.)-1.))*a; a*=.48; f*=2.1; } d=10.+(3.-i)*7.+m*m*13.-up; }
  else if(sc==4){ d=9.+n1(x*.05,s)*12.-up; float w=25.+3.*i,c=floor(x/w); for(float k=-1.;k<=1.;k++){ float id=c+k,cx=(id+.3+.4*h1(id+s))*w,hh=34.+h1(id*2.9+s)*52.-i*6.,half_=min((hh-up)*.15,3.+h1(id*4.7+s)*4.); float e=min(half_-abs(x-cx),hh-up); if(e>d){ d=e; win=step(abs(x-cx),.34)*step(fract(up*.11),.42)*step(up,hh-16.)*step(20.,up)*step(.45,h1(id*9.+floor(up*.11))); } } }
  else if(sc==5){ d=6.+(3.-i)*4.+n1(x*.03,s)*16.+cones(x,23.-2.*i,s)*48.-up; }
  else d=6.+(3.-i)*6.5+n1(x*.022,s)*13.+n1(x*.09,s+5.)*3.-up;
  return d; }
vec3 backdrop(vec2 p){
  vec2 s=p-uCam.xy; vec3 L=lightAt(p), A=ambient(p,.62); float day=dayAt(p); int sc=int(uTime.z+.5);
  vec3 sky=mix(uSkyTop.rgb,uSkyBot.rgb,clamp(s.y/uCam.w,0.,1.)); vec3 c=sky*(A+L*.20);
  if(uMap.z>.5||uScroll.w>.5){ // stars and slow clouds
    vec2 g=(s+vec2(uScroll.x*.06,uScroll.y*.1))/5.,id=floor(g); vec2 h=h22(id+9.); float d=length(fract(g)-.2-.6*h)*5.; float tw=.65+.35*sin(uTime.x*(1.+h.x*2.)*(1.-uTime.y)+h.y*40.);
    c+=vec3(.75,.8,1.)*step(.72,h22(id+31.).x)*smoothstep(.34,.05,d)*tw*(1.-day)*(.35+.65*h.y);
#if DETAIL > 0
    float cl=fbm(vec2((s.x+uScroll.x*.1)*.022+uTime.x*.006,(s.y+uScroll.y*.1)*.06)); c+=(sky*.5+.18)*(A*.6+L*.15)*smoothstep(.5,.85,cl)*.8;
#endif
  }
  if(uSun.w>0.&&uSun.z>0.){ float d=length(s-uSun.xy)/uSun.z; c+=vec3(1.,.55,.22)*(.55*exp(-max(d-1.,0.)*1.5)+.18*exp(-max(d-1.,0.)*.4))*uSun.w; c=mix(c,mix(vec3(1.6,1.45,1.05),vec3(1.5,1.02,.42),smoothstep(0.,1.,d)),smoothstep(1.+px/uSun.z,1.-px/uSun.z,d)); }
  for(int k=4-LAYERS;k<4;k++){ float i=float(k),z=i/3.,par=.07+.13*i; float up=uCam.w-s.y+uScroll.y*par*.25,dn=s.y+uScroll.z*par*.25,x=s.x+uScroll.x*par+i*137.;
    float d=shape(sc,i,x,up,dn),a=smoothstep(-px,px,d); if(a<=0.) continue;
    vec3 b=mix(uFar.rgb,uNear.rgb,z)*(.80+.34*fbm(vec2(x*.11,up*.16+i*9.))); if(sc==2){ vec2 q=vec2(x+3.*step(.5,fract(up/5.)),up)/vec2(6.,2.5); vec2 e=abs(fract(q)-.5); b*=1.-.16*smoothstep(.42,.5,max(e.x,e.y)); }
    if((sc==3||sc==4)&&d<5.) b=mix(b,mix(uAccent.rgb,b,.35),smoothstep(5.,1.,d+fbm(vec2(x*.3,up*.3))*4.)*.6);
    b=mix(b,uSkyBot.rgb*.9,(1.-z)*.38+.22*exp(-up*.045));
    vec3 lit=b*(A*(1.15-.25*z)+L*mix(.24,.58,z)); lit+=b*L*.30*smoothstep(1.4,0.,d); lit+=vec3(1.,.75,.42)*win*.38*(1.-day);
    c=mix(c,lit,a); }
  return c; }
vec3 rock(vec2 p,float d){
  const float e=.6; vec2 g=vec2(sdf(p+vec2(e,0.))-sdf(p-vec2(e,0.)),sdf(p+vec2(0.,e))-sdf(p-vec2(0.,e))); vec2 n=-g/max(length(g),.001);
  vec2 q=p/vec2(7.4,5.2); q+=(vec2(noise(p*.23),noise(p*.23+50.))-.5)*.75; vec2 ip=floor(q),fp=fract(q); float f1=9.,f2=9.; vec2 id=vec2(0.),to=vec2(0.);
#if DETAIL > 0
  for(int y=-1;y<=1;y++)for(int x=-1;x<=1;x++){ vec2 b=vec2(x,y),r=b+.15+.7*h22(ip+b)-fp; float l=dot(r,r); if(l<f1){ f2=f1; f1=l; id=ip+b; to=r; } else if(l<f2) f2=l; }
#else
  id=ip; to=fp-.5; vec2 ed=abs(fp-.5); f1=0.; f2=pow(1.-2.*max(ed.x,ed.y),2.)*.2;
#endif
  float crack=smoothstep(.02,.16,sqrt(f2)-sqrt(f1)),tone=h22(id+5.).x,gr=fbm(p*1.7),fine=noise(p*7.);
  vec3 c=mix(uRock.rgb,uDeep.rgb,smoothstep(0.,10.,d))*(.72+.30*tone+.36*(gr-.4)+.12*(fine-.5)); c*=mix(.50,1.,crack);
  vec2 bump=vec2(noise(p*1.7+vec2(.5,0.))-noise(p*1.7-vec2(.5,0.)),noise(p*1.7+vec2(0.,.5))-noise(p*1.7-vec2(0.,.5)));
  vec2 nn=normalize(n*smoothstep(3.6,0.,d)*1.5-to*.55*crack-bump*1.1+vec2(0.,-.18));
  float top=smoothstep(.25,.8,-n.y),moss=1.15+noise(vec2(p.x*.9,3.))*1.5+noise(vec2(p.x*3.1,9.))*.6; float m=top*smoothstep(moss+.45,moss-.25,d);
  c=mix(c,uAccent.rgb*(.52+.48*noise(p*vec2(5.,2.2))),m); c*=mix(1.,.26,smoothstep(7.,34.,d));
  vec3 L=lightAt(p); vec4 D=textureLod(tDir,suv(p),0.); vec2 ld=D.xy/max(length(D.xy),.0001); float diff=.42+.85*max(dot(nn,ld),0.);
  vec3 r=c*(ambient(p,1.)*(.86+.34*max(-nn.y,0.))+L*diff); r+=c*L*.32*smoothstep(.75,0.,d); return r; }
void main(){ px=uTime.w; vec2 p=uCam.xy+uv*uCam.zw; float d=-9.;
  if(uScroll.w<.5){ d=sdf(p); if(d>-2.&&d<2.) d+=(noise(p*1.15)-.5)*.42+(noise(p*.41+20.)-.5)*.34; }
  float a=smoothstep(-px,px,d); vec3 c=a<1.?backdrop(p):vec3(0.); if(a<1.) c*=1.-.35*exp(-max(-d,0.)*.55)*step(uScroll.w,.5); if(a>0.) c=mix(c,rock(p,d),a); o=vec4(c,1.); }";

    // ---- everything else: one quad each, shaped by its type -------------------------------------------------
    public const string ThingVertex = @"#version 330
layout(location=0) in vec2 a; layout(location=1) in vec2 b; layout(location=2) in vec4 c; layout(location=3) in vec4 d; layout(location=4) in float t; uniform vec4 uCam;
out vec2 p,q; out vec4 col; flat out vec4 par; flat out float kind;
void main(){ p=a; q=b; col=c; par=d; kind=t; vec2 s=(a-uCam.xy)/uCam.zw; gl_Position=vec4(s.x*2.-1.,1.-s.y*2.,0.,1.); }";
    public const string ThingFragment = Common + @"
in vec2 p,q; in vec4 col; flat in vec4 par; flat in float kind; out vec4 o; float px;
float box(vec2 a,vec2 b,float r){ vec2 d=abs(a)-b+r; return length(max(d,0.))+min(max(d.x,d.y),0.)-r; }
float seg(vec2 a,vec2 b,vec2 c){ vec2 u=a-b,v=c-b; return length(u-v*clamp(dot(u,v)/dot(v,v),0.,1.)); }
float cov(float d){ return smoothstep(px,-px,d); }
vec3 lit(vec3 c){ return c*(ambient(p,1.55)+lightAt(p)*1.05); }
void put(inout vec4 r,vec3 c,float a){ r=vec4(mix(r.rgb,c,a),mix(r.a,1.,a)); } // paint over what is there
void main(){ px=uTime.w; int k=int(kind+.5); float t=uTime.x; vec4 r=vec4(0.);
 if(k==0){ float f=max(0.,1.-length(q)); r=vec4(col.rgb*col.a*f*f,0.); }
 else if(k==1){ // plank
  float d=box(q,par.xy,.35),g=noise(vec2(p.x*.45+par.z,p.y*3.4)); vec3 c=col.rgb*(.62+.5*g); c*=mix(.62,1.18,smoothstep(par.y,-par.y,q.y)); c*=1.-.45*smoothstep(.16,.02,abs(abs(q.x)-par.x+.9)); r=vec4(lit(c),1.)*cov(d); }
 else if(k==2){ // tired stone
  float d=box(q,vec2(1.95,1.75),.5),g=fbm(p*1.3),cr=min(abs(q.x+.9*sin(q.y*1.7+par.y)),abs(q.y-.5*sin(q.x*2.1+par.y*3.))); vec3 c=col.rgb*(.62+.62*g)*mix(1.22,.62,smoothstep(-1.8,1.8,q.y)); c*=mix(.32,1.,smoothstep(.03,.14+par.x*.35,cr)); r=vec4(lit(c),1.)*cov(d); }
 else if(k==3){ // spikes: y runs from the base (0) to the point (1)
  float w=par.x*(1.-q.y),d=(abs(q.x)-w)*.85; vec3 c=mix(col.rgb*1.15,col.rgb*.55,smoothstep(-.12,.12,q.x/max(par.x,.1)+(.5-noise(p*2.))*.3)); c=mix(c*.7,c+.12,q.y); vec3 L=lit(c); L+=c*.10; r=vec4(L,1.)*cov(d)*step(q.y,1.); }
 else if(k==4){ // brambles
  vec2 g=p; float y1=mod(g.y,4.)-2.,x1=mod(g.x,4.)-2.; float a=abs(y1-1.4*sin(g.x*.8+floor(g.y/4.)*2.3))*.8,b=abs(x1-1.4*sin(g.y*.9+floor(g.x/4.)*1.7))*.8,c0=abs(mod(g.x+g.y*.8+sin(g.y*.6)*1.5,5.)-2.5)*.7;
  float th=.34+.26*smoothstep(.72,1.,sin(g.x*3.9+g.y*2.7)*sin(g.y*4.3-g.x*1.9)*1.4+.3),d=min(min(a,b),c0)-th; float tone=noise(p*1.4); vec3 c=mix(vec3(.38,.16,.24),vec3(.78,.36,.42),tone)*(1.1-.5*smoothstep(-.4,.1,d));
  r=vec4(lit(vec3(.17,.08,.14)),1.)*.80; put(r,lit(c)+c*.05,cov(d)); if(noise(p*2.3)>.86) put(r,lit(vec3(1.,.42,.5))*1.1,cov(d-.12));
  if(par.x>0.){ float e=par.x/.30,nn=noise(p*1.1+vec2(0.,t*3.)),h=smoothstep(0.,.35,e); vec3 f=mix(vec3(1.05,.28,.06),vec3(1.35,.80,.25),nn); r.rgb=mix(r.rgb,f*r.a,h*.85); r*=smoothstep(e*1.25-.35,e*1.25,nn+.12); } }
 else if(k==5){ // water: q.y = depth below the resting surface
  float s=.55+.34*sin(p.x*.45+t*2.4)+.24*sin(p.x*.23-t*1.6)+.10*sin(p.x*1.3+t*3.3),d=q.y-s; float a=smoothstep(-px,px,d); vec3 c=mix(vec3(.30,.70,.84),vec3(.045,.16,.30),smoothstep(0.,15.,d));
  float ca=pow(1.-abs(2.*noise(vec2(p.x*.33+t*.35,p.y*.42-t*.2)+noise(p*.3+t*.12)*1.3)-1.),5.); vec3 L=ambient(p,1.25)+lightAt(p)*.95; vec3 w=c*L+vec3(.5,.9,1.)*ca*L*.30*exp(-d*.09); w+=vec3(.75,.95,1.)*(L*.8+.05)*smoothstep(.55,.0,d); r=vec4(w,1.)*a*mix(.80,.97,smoothstep(0.,7.,d)); }
 else if(k==6){ // wind
  vec2 g=par.x<.5?vec2(p.x,p.y):vec2(p.y,par.x<1.5?p.x:-p.x); float sum=0.; for(int i=0;i<2;i++){ float w=1.15+.75*float(i),id=floor(g.x/w+float(i)*.37),h=h1(id+float(i)*77.),fx=fract(g.x/w+float(i)*.37)-.5-.22*sin(g.y*.13+h*9.); float ph=fract((g.y+t*(34.+46.*h))/(24.+20.*h1(id*3.+float(i)))+h); sum+=step(.42,h1(id*7.3+float(i)))*smoothstep(.0,.03,ph)*smoothstep(.36,.03,ph)*smoothstep(.17,.0,abs(fx)); }
  float ed=smoothstep(0.,2.,min(q.x,par.z-q.x))*smoothstep(0.,3.,min(q.y,par.w-q.y)+1.); vec3 L=ambient(p,1.)*.75+lightAt(p)*.55; r=vec4(vec3(.8,.9,1.)*L*(sum*.75+.05),0.)*ed; }
 else if(k==7){ // lantern: origin at the ground, par.x = lit
  vec3 iron=vec3(.50,.42,.40); float post=box(q-vec2(0.,-1.9),vec2(.24,1.9),.1),foot=box(q-vec2(0.,-.22),vec2(1.05,.26),.15); r=vec4(lit(iron),1.)*cov(min(post,foot)); vec2 g=q-vec2(0.,-6.3); float ta=1.+.10*(g.y+2.3)*-1.;
  float outer=box(vec2(g.x*(1.+g.y*.045),g.y),vec2(2.25,2.5),.5),inner=box(vec2(g.x*(1.+g.y*.045),g.y),vec2(1.75,2.0),.35); put(r,par.x>.5?mix(vec3(1.15,.62,.22),vec3(1.7,1.25,.62),exp(-dot(g-vec2(0.,.5),g-vec2(0.,.5))*.35)):lit(vec3(.20,.20,.32))+vec3(.03,.035,.07),cov(inner));
  put(r,lit(iron*1.15),cov(max(outer,-inner))); put(r,lit(iron),cov(abs(g.x)-.10)*cov(inner)*.75); float cap=max(abs(g.x)-1.6-(g.y+2.4)*1.25,abs(g.y+3.)-.75); put(r,lit(iron*1.3),cov(cap)); put(r,lit(iron),cov(abs(length(g-vec2(0.,-4.3))-.55)-.16));
  if(par.x>.5){ vec2 f=g-vec2(0.,1.1); float h=clamp(-f.y/2.7,0.,1.),wd=.78*(1.-h)*(.55+h*.9); f.x+=sin(t*7.+par.y+h*4.)*.22*h; float e=max(abs(f.x)-wd,-f.y-2.7); e=max(e,f.y-.5); put(r,mix(vec3(2.6,2.3,1.6),vec3(2.2,1.1,.35),h),smoothstep(.12,-.12,e)); } else r.rgb+=vec3(.10,.12,.30)*(.6+.4*sin(t*2.5))*exp(-dot(g,g)*.8)*r.a; }
 else if(k==8){ // beacon stand, origin at the ground
  float y=-q.y,w=y<1.4?5.6-y*.6:y<8.6?1.9+.22*pow(abs(y-5.)/3.6,2.)*2.:1.9+(y-8.6)*1.55; float d=max(abs(q.x)-w,max(-y,y-12.)); float fl=.5+.5*cos(q.x/max(w,.1)*7.5); vec3 c=mix(vec3(.80,.74,.78),vec3(.42,.36,.46),abs(q.x)/max(w,1.)); c*=.78+.22*fl*step(1.4,y)*step(y,8.6)+.22*step(8.6,y); c*=.85+.25*fbm(p*1.1); r=vec4(lit(c),1.)*cov(d*.8); float rim=box(q-vec2(0.,-12.2),vec2(7.1,.55),.4); put(r,lit(vec3(.92,.84,.76)),cov(rim)); if(par.x<.5) r.rgb+=vec3(.55,.18,.06)*(.7+.3*sin(t*2.2))*exp(-abs(q.y+12.9)*1.6)*step(abs(q.x),5.)*r.a; }
 else if(k==9){ // fire: q.y runs from 0 at the bottom to 1 at the tip
  float n=fbm(vec2(p.x*.30*par.y,p.y*.24*par.y+t*4.2)),h=q.y+(n-.45)*.55; float w=(1.-smoothstep(.0,1.,h))*(.55+.75*smoothstep(-.1,.25,q.y)); float f=smoothstep(0.,.55,w-abs(q.x+(n-.5)*.5*q.y))*par.x; vec3 c=mix(vec3(.95,.17,.03),vec3(1.25,.62,.12),smoothstep(.12,.6,f)); c=mix(c,vec3(1.45,1.15,.55),smoothstep(.62,1.,f*(1.1-q.y*.6))); float al=min(1.,f*2.4); r=vec4(c*al,al*.96); }
 else if(k==10||k==31){ // the smallest sun, or (31) the pale memory of your best run. par: heat, lean, face, flash; col.a = feet phase, col.r = blink, col.g = in the air
  float heat=par.x; vec2 g=q; float h=clamp((1.1-g.y)/4.9,0.,1.); g.x-=par.y*h*h*2.1+sin(t*10.+h*3.4)*.36*h*h+sin(t*17.+h*6.)*.12*h; float wob=1.+.04*sin(t*9.);
  float ball=length((g-vec2(0.,.55))*vec2(1.,1.02))-1.92*wob,tip=abs(g.x)-1.85*pow(max(1.-h,0.),.82)*(1.-.22*h); tip=max(tip,max(g.y-.6,-3.9-g.y)); float d=min(ball,tip); vec3 hot=mix(vec3(1.10,.44,.22),vec3(1.22,1.08,.72),heat),mid=mix(vec3(.85,.20,.10),vec3(1.22,.66,.16),heat),out_=mix(vec3(.45,.07,.07),vec3(1.12,.32,.06),heat);
  int fl=int(col.b*8.+.5); if(fl>0){ vec3 A,B,C2; if(fl==1){A=vec3(.92,1.08,1.25);B=vec3(.24,.66,1.30);C2=vec3(.08,.22,1.05);}else if(fl==2){A=vec3(1.0,1.2,.85);B=vec3(.38,1.05,.24);C2=vec3(.07,.62,.16);}else if(fl==3){A=vec3(1.14,.98,1.25);B=vec3(.74,.34,1.25);C2=vec3(.36,.09,.98);}else if(fl==4){A=vec3(1.22,1.04,1.08);B=vec3(1.22,.42,.66);C2=vec3(1.02,.11,.38);}else if(fl==5){A=vec3(1.24,1.20,1.08);B=vec3(1.20,1.04,.68);C2=vec3(1.0,.66,.20);}else{ vec3 hu=vec3(0.,2.09,4.19); A=vec3(1.18); B=.72+.55*cos(hu+t*2.2+h*2.5); C2=.55+.55*cos(hu+t*2.2+1.4+h*2.5); } float k2=mix(.42,1.,heat); hot=A*k2; mid=B*k2; out_=C2*k2; }
  float in_=clamp(-d/1.7,0.,1.)*(1.-h*.55); vec3 c=mix(out_,mid,smoothstep(0.,.35,in_)); c=mix(c,hot,smoothstep(.28,.78,in_)); c=mix(c,vec3(1.7,1.55,1.15),par.w);
  float ft=col.a,a1=sin(ft)*.55,a2=sin(ft+3.1416)*.55; if(col.g<.5){ float f1=length((q-vec2(-.75+a1*.8,2.25-max(0.,cos(ft))*.35))*vec2(1.,1.25))-.52,f2=length((q-vec2(.75+a2*.8,2.25-max(0.,-cos(ft))*.35))*vec2(1.,1.25))-.52; r=vec4(out_*.85,1.)*cov(min(f1,f2)); }
  put(r,c,smoothstep(.10,-.10,d)); vec2 e=q-vec2(par.z*.50,.30); float side=sign(e.x); e.x=abs(e.x)-.70; float ey=length(e*vec2(1.,mix(.66,3.8,col.r)))-.36; put(r,vec3(0.),cov(ey-.05)); if(col.r<.5) put(r,vec3(1.1),cov(length(e-vec2(-.10*side,-.24))-.12)); }
 else if(k==11){ // the Cold. par: look, seed, fade
  float s=par.y; vec2 g=q; float hem=1.9+.55*sin(g.x*3.1+t*5.+s)+.3*sin(g.x*5.3-t*3.); float d=g.y<-.3?length(g-vec2(0.,-.3))-2.35:max(abs(g.x)-2.35-.12*(g.y+.3),g.y-hem); float in_=clamp(-d/1.6,0.,1.),n=noise(vec2(g.x*.9+s,g.y*.8-t*.9)); vec3 c=mix(vec3(.80,1.0,1.45),vec3(.24,.42,.95),smoothstep(-2.4,2.,g.y)); c=mix(vec3(1.05,1.3,1.6),c,smoothstep(0.,.5,in_)); c*=.82+.36*n;
  float a=smoothstep(.12,-.12,d)*mix(.92,.45,smoothstep(.2,2.4,g.y)); r=vec4(c,1.)*a; vec2 e=g-vec2(par.x*.6,-.55); e.x=abs(e.x)-.85; float ey=length(e*vec2(1.,.72)+vec2(0.,-abs(e.x)*.2))-.42; put(r,vec3(.02,.03,.12),cov(ey)); float mo=length((g-vec2(par.x*.6,.75))*vec2(1.,1.4))-.26; put(r,vec3(.03,.05,.16),cov(mo)); r*=par.z; }
 else if(k==12){ // star shard
  float d=(abs(q.x)/1.35+abs(q.y)/2.15-1.)*1.1; vec3 ir=.5+.5*cos(vec3(0.,1.8,3.6)+t*1.4+q.y*1.1+par.x); float fac=q.x*q.y>0.?1.:.62; vec3 c=par.y>.5?mix(vec3(1.25,.86,.24),vec3(1.4,1.2,.62),.5+.5*sin(t*2.+q.y))*(.72+.5*fac):mix(vec3(.55,.95,1.25),ir*vec3(1.,1.1,1.4),.35)*(.75+.65*fac); c+=smoothstep(.55,0.,length(q-vec2(-.25,-.5)))*.9; r=vec4(c,1.)*cov(d); float gl=pow(max(0.,1.-abs(q.x)*2.6),3.)*max(0.,1.-abs(q.y)/5.)+pow(max(0.,1.-abs(q.y)*2.6),3.)*max(0.,1.-abs(q.x)/5.); vec3 hg=par.y>.5?vec3(1.1,.75,.25):vec3(.45,.85,1.1); r.rgb+=hg*gl*(.35+.35*sin(t*2.6+par.x))+hg*.5*exp(-dot(q,q)*.20)*.8; }
 else if(k==13){ float h=clamp(-q.y/2.2,0.,1.); float d=min(length(q)-.62,max(abs(q.x)-.58*(1.-h),max(q.y,-q.y-2.2))); r=vec4(vec3(.55,.85,1.)*(ambient(p,1.6)+lightAt(p))+vec3(.12,.24,.32),1.)*cov(d)*.92; }
 else if(k==14){ float w=par.x*(1.-q.y*q.y),d=abs(q.x)-w; r=vec4(lit(col.rgb*(.50+.58*q.y)),1.)*cov(d)*step(0.,q.y)*step(q.y,1.); }
 else if(k==15){ // the great cold sun; par.x = how awake it is
  float R=17.,d=length(q),a=smoothstep(px*1.5,-px*1.5,d-R); vec2 g=q/R; float z=sqrt(max(0.,1.-dot(g,g))); vec2 s=g/(.55+.45*z)*1.6; float n=fbm(s*2.6+4.),cr=abs(2.*noise(s*3.1+n*1.6)-1.); vec3 c=mix(vec3(.17,.16,.26),vec3(.46,.43,.58),n)*(.35+.75*z); c+=vec3(1.7,.55,.16)*smoothstep(.10,0.,cr)*(.55+.35*sin(t*1.7+n*9.))*(.4+.6*z);
  vec3 h=mix(vec3(1.7,.95,.32),vec3(2.1,1.9,1.35),z)*(.9+.25*fbm(s*3.+vec2(t*.25,t*.13))); c=mix(c,h,par.x); r=vec4(c,1.)*a; float e=max(0.,d-R); float ray=.8+.35*noise(vec2(atan(q.y,q.x)*5.,t*.5)); r.rgb+=(1.-a)*(mix(vec3(.18,.16,.30),vec3(1.5,.75,.28)*ray,par.x)*exp(-e*mix(.33,.13,par.x)))*(1.-smoothstep(R*1.6,R*2.2,d)); }
 else if(k==17){ float w=par.x*pow(1.-q.y,.7),x=q.x+sin(q.y*4.+par.y)*.22*par.z; r=vec4(lit(mix(col.rgb,col.rgb*.6,q.y)+par.w*.15*(1.-abs(x/max(w,.05)))),1.)*cov(abs(x)-w)*step(0.,q.y)*step(q.y,1.); }
 else if(k==18){ // the rising Cold; q.y = depth below its edge
  float e=1.6*sin(p.x*.30+t*1.7)+2.2*(fbm(vec2(p.x*.09+t*.12,t*.3))-.5)*4.,d=q.y-e; float cr=1.-abs(2.*noise(vec2(p.x*.55,p.y*.17+t*.8))-1.); float a=smoothstep(-px,px,d+cr*cr*2.6); vec3 c=mix(vec3(.34,.55,.92),vec3(.03,.06,.17),smoothstep(0.,20.,d)); c+=vec3(.22,.34,.50)*pow(cr,7.)*exp(-max(d,0.)*.12); c+=vec3(.75,.95,1.15)*smoothstep(1.5,0.,abs(d+cr*cr*1.6))*.60; c*=.8+.4*fbm(p*.22+vec2(0.,t*.7)); r=vec4(c,1.)*a*.97; r.rgb+=(1.-a)*vec3(.16,.30,.62)*exp(d*.26); }
 else if(k==19){ // puffcap: origin on the ground, two tiles wide. par: squash, seed
  float s=par.x; vec2 g=vec2(q.x/(1.+s*.35),q.y/(1.-s*.45)); float cap=max(length((g-vec2(0.,-2.0))*vec2(.55,1.))-2.0,g.y+1.75+.18*sin(g.x*2.2)); float st=max(abs(g.x)-.62-.25*smoothstep(-1.2,0.,g.y),max(-g.y-2.4,g.y)); vec3 stem=vec3(.86,.78,.88)*(1.-.35*abs(g.x)); r=vec4(lit(stem),1.)*cov(st);
  vec3 c=mix(vec3(1.0,.42,.68),vec3(.58,.16,.44),smoothstep(-4.,-1.8,g.y)); float sp=smoothstep(.40,.26,length((g-vec2(-1.7,-2.9))*vec2(1.,1.2)))+smoothstep(.48,.34,length((g-vec2(.35,-3.35))*vec2(1.,1.3)))+smoothstep(.34,.22,length((g-vec2(2.0,-2.6))*vec2(1.,1.2))); c=mix(c,vec3(1.35,1.1,1.25),min(1.,sp)); put(r,lit(c)*.8+c*(.38+.12*sin(t*2.+par.y)+s*.6),cov(cap)); r.rgb+=vec3(.9,.35,.62)*(.10+.25*s)*exp(-max(cap,0.)*.9)*(1.-r.a*.6); }
 else if(k==20){ // fuse root, one tile. par: joins left, right, up, down. col.a: how it burns (0 dry, 1 fire, 2 ash)
  vec2 c=vec2(2.); float d=9.; vec2 wob=vec2(noise(p*.9)-.5,noise(p*.9+30.)-.5)*.7; vec2 g=q+wob; if(par.x>.5)d=min(d,seg(g,c,vec2(0.,2.)));if(par.y>.5)d=min(d,seg(g,c,vec2(4.,2.)));if(par.z>.5)d=min(d,seg(g,c,vec2(2.,0.)));if(par.w>.5)d=min(d,seg(g,c,vec2(2.,4.)));d=min(d,length(g-c)); float n=noise(p*3.); vec3 w=mix(vec3(.46,.32,.19),vec3(.80,.60,.34),n);
  float hair=abs(fract((p.x+p.y)*.9)-.5)-.18; if(col.a>1.5) w=vec3(.13,.11,.11)*(.7+.6*n); r=vec4(lit(w)*mix(.75,1.15,step(0.,hair)),1.)*cov(d-.46); if(col.a<1.5&&col.a>.5){ vec3 f=mix(vec3(1.5,.5,.08),vec3(1.7,1.3,.5),noise(p*2.+vec2(0.,t*7.))); r=vec4(f,1.)*cov(d-.7); r.rgb+=vec3(1.,.45,.10)*exp(-d*.9)*.8*(1.-r.a); } }
 else if(k==21){ // gate of roots, one tile. par.x: how far open
  float g=min(abs(q.x-1.+.45*sin(p.y*.8)),abs(q.x-3.+.45*sin(p.y*.7+2.)))-.72,x=abs(mod(p.y+.5*sin(p.x*1.3),2.6)-1.3)-.34; float d=min(g,x),n=fbm(p*vec2(2.2,.7)); vec3 c=mix(vec3(.30,.20,.13),vec3(.66,.47,.28),n)*mix(1.15,.6,smoothstep(-.6,.1,d)); float a=smoothstep(par.x*1.3-.25,par.x*1.3,noise(p*1.2)+.02); r=vec4(lit(vec3(.10,.07,.06)),1.)*.75*a; put(r,lit(c),cov(d)*a); r*=step(par.x,.98); }
 else if(k==22){ // stones that come and go. par: how solid, kind (0 raised by a bell, 1 of the dark, 2 of light), blink
  float e=par.x,n=fbm(p*.9+par.y*9.); vec2 m=vec2(mod(p.x,4.)-2.,q.y-2.); float edge=min(q.y,4.-q.y); vec3 a=par.y<.5?vec3(.78,.70,.52):par.y<1.5?vec3(.33,.27,.60):vec3(.60,.44,.21),gl=par.y<.5?vec3(1.,.85,.5):par.y<1.5?vec3(.62,.50,1.15):vec3(1.25,.92,.45);
  vec3 c=a*(.55+.75*n)*mix(1.25,.7,smoothstep(0.,4.,q.y)); c*=mix(.55,1.,smoothstep(.0,.35,abs(abs(m.x)-1.98))); vec3 b=lit(c)+gl*(par.y>.5?.16:.05); if(par.y>.5&&par.y<1.5){ vec2 h=h22(floor(p*1.3)); b+=vec3(.8,.8,1.3)*step(.86,h.x)*smoothstep(.35,.1,length(fract(p*1.3)-.5))*(.6+.4*sin(t*2.+h.y*30.)); } b+=gl*smoothstep(.55,.05,q.y)*.55; r=vec4(b,1.)*e*par.z;
  float line=smoothstep(.30,.10,q.y)+smoothstep(.12,.0,4.-q.y)*.5; r+=vec4(gl*line*(.30+.12*sin(t*1.7+p.x*.3)),0.)*(1.-e)*(1.-par.w); }
 else if(k==23){ // ice block, one tile. par.x: how solid
  float n=fbm(p*.5); vec2 h=h22(floor(p/4.)+3.),g=fract(p/4.)-.5; float facet=dot(g,normalize(h-.5+.001)),st=fract((p.x+p.y)*.085+h.x*.5+noise(p*.3)*.25); vec3 c=mix(vec3(.40,.60,.80),vec3(.70,.88,1.),.5+facet*.8); c*=.80+.35*n; c+=vec3(.28,.32,.34)*(smoothstep(.10,.0,abs(st-.5))+.5*smoothstep(.05,.0,abs(st-.72))); vec2 jo=.5-abs(g); c=mix(c*.55,c,smoothstep(.0,.07,min(jo.x,jo.y))); c+=vec3(.25)*smoothstep(.16,.07,jo.y)*step(g.y,0.); vec3 L=ambient(p,1.6)+lightAt(p)*1.1; float a=smoothstep(1.-par.x*1.2,1.2-par.x*1.2+.02,noise(p*1.7)*.9+.1); r=vec4(c*L+vec3(.03,.07,.11),1.)*.86*a; }
 else if(k==24){ // the sheen of an icy floor. q.y: depth
  float a=smoothstep(1.7,.2,q.y+noise(vec2(p.x*1.3,2.))*.7); vec3 c=mix(vec3(.62,.76,.88),vec3(.34,.56,.76),q.y*.8); c+=.35*pow(noise(vec2(p.x*.7-uCam.x*.35,5.)),4.); r=vec4(lit(c),1.)*a*cov(-q.y+.02); r.rgb+=lightAt(p)*smoothstep(.35,.0,abs(q.y-.12))*.5*a; }
 else if(k==25){ // bell, hanging from q=(0,-9). par: swing, glow, order+1, rung
  float s=par.x; vec2 g=q-vec2(0.,-8.); g=vec2(g.x*cos(s)-g.y*sin(s),g.x*sin(s)+g.y*cos(s))+vec2(0.,-8.); float rope=max(abs(g.x)-.13,max(-g.y-9.,g.y+1.)); r=vec4(lit(vec3(.5,.42,.36)),1.)*cov(rope); float h=clamp((g.y+1.2)/5.,0.,1.),w=1.05+1.0*h*h+.75*smoothstep(.78,1.,h); float d=max(abs(g.x)-w,max(-g.y-1.2,g.y-3.8)); d=max(d,1.1-length((g-vec2(0.,.25))*vec2(1.,1.))-.0-step(-.9,g.y)*3.); d=max(abs(g.x)-w,max(-g.y-1.2,g.y-3.8)); vec3 c=mix(vec3(1.05,.78,.34),vec3(.44,.27,.11),smoothstep(-.8,1.6,g.x/w)); c*=.82+.25*step(.12,abs(fract(g.y*.55)-.5)); put(r,lit(c)+vec3(1.1,.72,.26)*(.12+par.y*.95),cov(d)); put(r,lit(vec3(.9,.66,.3))+par.y*.5,cov(length(g-vec2(0.,4.1))-.5)); r.rgb+=vec3(1.,.68,.25)*par.y*.55*exp(-max(d,0.)*.55)*(1.-r.a)*smoothstep(7.,4.,abs(q.x))*smoothstep(8.,5.,q.y); for(float i=0.;i<par.z;i++) put(r,mix(vec3(.55,.46,.36),vec3(1.5,1.15,.5),max(par.y,par.w)),cov(length(q-vec2((i-(par.z-1.)*.5)*1.5,-10.6))-.42)); }
 else if(k==26){ // what follows you. par: look, dazed
  float n=fbm(q*.28+vec2(t*.3,-t*.5)),d=length(q*vec2(.92,1.))-7.4+(n-.5)*4.5+smoothstep(2.,8.,q.y)*2.*sin(q.x*1.2+t*3.); float a=smoothstep(1.2,-1.2,d); vec3 c=mix(vec3(.20,.27,.50),vec3(.015,.02,.055),smoothstep(0.,-2.6,d)); c+=vec3(.12,.16,.30)*n*.35; r=vec4(c,1.)*a*.96; r.rgb+=vec3(.10,.15,.36)*exp(-max(d,0.)*.45)*(1.-r.a)*smoothstep(13.,9.5,max(abs(q.x),abs(q.y))); vec2 e=q-vec2(par.x*1.6,-1.2); e.x=abs(e.x)-2.3; float ey=length(e*vec2(1.,par.y>.5?4.:.8)+vec2(0.,-abs(e.x)*.4))-.85; put(r,vec3(1.1,1.35,1.7),cov(ey)); r.rgb+=vec3(.45,.6,1.)*exp(-max(ey,0.)*1.1)*.5*a; float mo=max(abs(q.y-2.7-.2*q.x*q.x*.12)-.8+.6*abs(fract(q.x*.8+.5)-.5)*2.,abs(q.x-par.x)-3.); put(r,vec3(.55,.70,1.05),cov(mo)*.85); }
 else if(k==27){ // the Long Winter. par: open crack, look, anger, warmed
  float an=atan(q.y,q.x),sp=abs(fract(an*2.228+.5)-.5)*2.; float len=length(q*vec2(.93,1.)); float R=8.2+1.7*pow(1.-sp,2.)*(1.+.25*sin(t*2.+floor(an*2.228+.5)*2.)); float d=len-R+ 1.4*sin(q.x*1.9+t*2.)*smoothstep(2.5,7.,q.y); vec2 g=q*.34; float c1=abs(2.*noise(g*1.2+7.)-1.),c2=abs(2.*noise(g*2.6+19.)-1.),z=clamp(1.-len/9.5,0.,1.);
  vec3 c=mix(vec3(.46,.66,.92),vec3(.07,.13,.32),smoothstep(-7.,7.,q.y+q.x*.3)); c=mix(c,vec3(.80,.95,1.10),smoothstep(1.3,0.,-d)*.65); c+=vec3(.35,.48,.6)*(pow(1.-c1,10.)*.45+pow(1.-c2,12.)*.25); c*=.82+.35*z; c=mix(c,c*vec3(1.35,.95,.75)+vec3(.35,.16,.03),par.w); float a=smoothstep(.14,-.14,d); r=vec4(c*(ambient(p,.6)+.44)+lightAt(p)*c*.10,1.)*a; r.rgb+=mix(vec3(.16,.30,.66),vec3(1.,.5,.16),par.w)*exp(-max(d,0.)*.38)*(1.-r.a)*.9*smoothstep(15.,11.,max(abs(q.x),abs(q.y)));
  vec2 e=q-vec2(par.y*1.3,-2.6); float sd=sign(e.x); e.x=abs(e.x)-3.1; float brow=e.y+1.1-(par.w>.5?-.35:.55)*e.x*(1.+par.z*.5); float ey=max(length(e*vec2(.85,par.w>.5?1.6:1.))-1.35,-brow); put(r,vec3(.01,.02,.07),cov(ey-.25)); put(r,mix(mix(vec3(.75,1.1,1.6),vec3(1.7,.75,.55),par.z*.8),vec3(1.6,1.2,.6),par.w),cov(length(e*vec2(1.,par.w>.5?1.8:1.1))-.62)*step(ey,0.));
  float cx=q.x-.55*sin(q.y*2.1)-.3*sin(q.y*4.7+1.),cd=abs(cx)-(.20+.75*par.x)*smoothstep(.0,1.2,q.y-.2)*smoothstep(7.2,5.,q.y); cd=max(cd,max(.2-q.y,q.y-7.2)); float glow=max(par.x,par.w); put(r,mix(vec3(.05,.10,.26),mix(vec3(1.5,.45,.08),vec3(1.6,1.15,.5),noise(vec2(q.y,t*3.))),glow),cov(cd-.08)); r.rgb+=vec3(1.1,.38,.07)*glow*exp(-max(cd,0.)*.62)*a*(.65+.25*sin(t*9.)); r*=1.-smoothstep(.55,1.,par.w)*1.; }
 else if(k==28){ float e=(1.-abs(q.x))*(.55+.45*sin(t*26.)); r=vec4(vec3(.32,.55,1.)*e*e*col.a*(.35+.65*q.y),0.); }
 else if(k==30){ // a star's place in the sky; par.x: hung
  float a=length(q); if(par.x<.5){ float ring=abs(a-1.35)-.14; r=vec4(vec3(.62,.70,1.1)*(.55+.25*sin(t*2.+par.y)),1.)*cov(ring)*.8; r.rgb+=vec3(.25,.30,.55)*exp(-a*a*.35)*.5; }
  else { float an=atan(q.x,-q.y)+.25*sin(t*.7+par.y),w=cos(an*2.5); float rr=1.05+1.15*pow(abs(w),2.2); float d=(a-rr)*.72; r=vec4(mix(vec3(1.0,1.02,1.25),vec3(1.5,1.4,1.15),smoothstep(0.,-1.2,d)),1.)*cov(d); float gl=pow(max(0.,1.-abs(q.x)*1.8),3.)*max(0.,1.-abs(q.y)/6.5)+pow(max(0.,1.-abs(q.y)*1.8),3.)*max(0.,1.-abs(q.x)/6.5); r.rgb+=vec3(.7,.75,1.1)*gl*(.5+.2*sin(t*1.9+par.y))+vec3(.28,.32,.60)*exp(-a*a*.09)*(1.-r.a); } }
 else if(k==32){ // hats, sitting on q=(0,0). par: which, lean
  vec2 g=q; g.x-=par.y*.35; vec3 c; float d; int w=int(par.x+.5);
  if(w==1){ float a=atan(g.y+.9,g.x),l=length(g-vec2(0.,-.9)); d=l-(.85+.35*cos(a*5.)); r=vec4(vec3(1.05,.55,.75)*(.85+.2*cos(a*5.)),1.)*cov(d*.8); put(r,vec3(1.1,.9,.35),cov(l-.42)); }
  else if(w==2){ d=max(abs(g.x)-(1.15+g.y*.40),max(g.y,-g.y-2.9)); c=fract((g.x+g.y)*.75)<.5?vec3(1.0,.36,.60):vec3(.30,.68,1.0); r=vec4(c,1.)*cov(d*.9); put(r,vec3(1.15,1.05,.6),cov(length(g-vec2(0.,-3.0))-.42)); }
  else if(w==3){ float b=length(g-vec2(-.3*g.y*g.y*.18,0.)); d=max(b-1.6*(1.+g.y*.18),g.y); d=max(abs(g.x+g.y*g.y*.10)-1.35*(1.+g.y*.33),max(g.y,-g.y-2.7)); r=vec4(vec3(.86,.18,.18)*(.85+.3*noise(p*3.)),1.)*cov(d*.9); put(r,vec3(1.02)*(.85+.25*noise(p*4.)),cov(box(g-vec2(0.,-.1),vec2(1.6,.42),.4))); put(r,vec3(1.05),cov(length(g-vec2(-.72,-2.75))-.5)); }
  else if(w==4){ d=min(box(g-vec2(0.,-.12),vec2(1.95,.24),.2),box(g-vec2(0.,-1.4),vec2(1.12,1.3),.15)); r=vec4(vec3(.15,.12,.20)+.10*smoothstep(-.9,.2,g.x)*(1.-smoothstep(.2,.9,g.x)),1.)*cov(d); put(r,vec3(.52,.16,.20),cov(box(g-vec2(0.,-.62),vec2(1.12,.26),.02))); }
  else { float z=abs(fract(g.x*.72+.5)-.5)*2.; d=max(abs(g.x)-1.45,max(g.y,-g.y-.8-1.1*(1.-z))); r=vec4(mix(vec3(1.15,.82,.22),vec3(.80,.48,.08),smoothstep(-1.4,1.4,g.x)),1.)*cov(d*.8); put(r,vec3(1.1,.22,.32),cov(length(g-vec2(0.,-.45))-.26)); } r.rgb*=.9; }
 else if(k==33){ // the moth. par: facing
  float f=abs(sin(t*17.))*.85+.15; vec2 g=vec2(abs(q.x)/f,q.y); float wi=min(length((g-vec2(1.05,-.45))*vec2(.78,1.))-.95,length((g-vec2(.85,.55))*vec2(.9,1.15))-.68); vec3 c=mix(vec3(1.05,.95,.72),vec3(.62,.46,.32),smoothstep(-.9,.0,wi)); c=mix(c,vec3(.35,.24,.28),smoothstep(.34,.24,length((g-vec2(1.2,-.45))*vec2(1.,1.)))); r=vec4(c,1.)*cov(wi*.8); put(r,vec3(1.1,1.0,.8),cov(length(q*vec2(1.9,1.))-.72)); r.rgb+=vec3(.55,.45,.28)*exp(-dot(q,q)*.22)*.7; }
 else if(k==34){ // lamp on a hook, centre at the flame
  vec3 br=vec3(.72,.58,.38); float ch=max(abs(q.x)-.16+.08*step(.5,fract(q.y*.8)),max(-q.y-12.,q.y+2.4)); r=vec4(lit(vec3(.5,.44,.42)),1.)*cov(ch); float gl=length(q*vec2(1.05,.92))-1.75; put(r,mix(vec3(1.25,.75,.30),vec3(1.55,1.30,.80),exp(-dot(q,q)*.7)),cov(gl)); put(r,lit(br)*1.1,cov(box(q-vec2(0.,-2.05),vec2(1.35,.42),.25))); put(r,lit(br),cov(box(q-vec2(0.,1.95),vec2(1.15,.32),.25))); put(r,lit(br),cov(abs(abs(q.x)-1.72+.10*q.y*q.y)-.10)*step(abs(q.y),1.7)); }
 else if(k==35){ // the lantern keeper, origin at the ground
  float br=sin(t*1.6)*.10; vec2 g=q-vec2(0.,br*step(q.y,-2.)); float y=-g.y; float coat=max(abs(g.x+.05*y)-(2.25-.23*y),max(-y,y-6.2)); vec3 cl=mix(vec3(.38,.32,.50),vec3(.24,.19,.34),smoothstep(5.,0.,y))*(.85+.3*noise(p*vec2(3.,.8))); r=vec4(lit(cl),1.)*cov(coat); put(r,lit(vec3(.62,.44,.28)),cov(abs(g.x+.05*y)-.10)*step(y,5.4)*step(.6,y)*.7);
  vec2 hd=g-vec2(-.1,-7.3); put(r,lit(vec3(.66,.50,.38)),cov(length(hd)-1.35)); put(r,lit(vec3(.66,.66,.72)),cov(max(length((hd-vec2(.1,1.1))*vec2(1.,.8))-1.05,-(hd.y-.25)))); put(r,vec3(.12,.08,.10),cov(length((vec2(abs(hd.x-.35)-.42,hd.y+.12))*vec2(1.,.8))-.17)); put(r,lit(vec3(.88,.60,.50)),cov(length(hd-vec2(.42,.32))-.24)); put(r,lit(vec3(.42,.33,.55)),cov(min(box(hd-vec2(0.,-.95),vec2(1.95,.20),.15),max(length((hd-vec2(-.2,-1.))*vec2(.9,.72))-1.25,hd.y+.95))));
  put(r,lit(vec3(.38,.32,.50)),cov(seg(g,vec2(1.,-4.7),vec2(3.0,-4.3))-.42)); vec2 l=g-vec2(3.5,-3.1); put(r,lit(vec3(.6,.5,.4)),cov(abs(length(l-vec2(0.,-1.1))-.55)-.09)); put(r,vec3(1.35,1.02,.52),cov(box(l,vec2(.72,.88),.25))); put(r,lit(vec3(.6,.5,.4)),cov(min(box(l-vec2(0.,-.95),vec2(.85,.16),.1),box(l-vec2(0.,.95),vec2(.85,.16),.1)))); r.rgb+=vec3(.9,.55,.2)*exp(-dot(l,l)*.28)*.5; }
 else if(k==36){ // something to find. par.x: which
  float a=length(q); int w=int(par.x+.5); vec3 gc=w==0?vec3(1.,.55,.18):w==1?vec3(.35,.72,1.):w==2?vec3(.95,.68,.36):w==3?vec3(1.,.36,.22):vec3(.95,.88,.62); r=vec4(gc*exp(-a*a*.10)*.55,0.); float ring=abs(a-3.4-.15*sin(t*2.))-.10; put(r,gc*1.1,cov(ring)*.75); for(float i=0.;i<3.;i++){ float an=t*1.3+i*2.094; put(r,vec3(1.3),cov(length(q-3.4*vec2(cos(an),sin(an)))-.24)); }
  if(w==0){ vec2 g=q; float h=clamp((1.-g.y)/3.2,0.,1.); g.x+=sin(t*8.+h*4.)*.25*h; float d=min(length(g-vec2(0.,.6))-1.15,max(abs(g.x)-1.1*(1.-h),max(g.y-.6,-2.2-g.y))); put(r,mix(vec3(1.2,.42,.08),vec3(1.4,1.15,.6),smoothstep(.0,-.9,d)),cov(d)); }
  else if(w==1){ float d=abs(length(q*vec2(1.,.92))-1.75)-.22; put(r,vec3(.45,.72,1.)*.45,cov(length(q*vec2(1.,.92))-1.75)*.6); put(r,vec3(.75,1.05,1.35),cov(d)); put(r,vec3(1.3),cov(length(q-vec2(-.7,-.7))-.32)); }
  else if(w==2){ float an=atan(q.y,q.x),d=abs(fract(a*1.15-an/6.2832)-.5)/1.15-.20; d=max(d,max(a-2.1,.45-a)); put(r,vec3(1.05,.76,.42)*(.8+.3*step(.5,fract(an*3.))),cov(d)); put(r,vec3(1.05,.76,.42),cov(seg(q,vec2(1.9,.6),vec2(2.5,2.3))-.24)); }
  else if(w==3){ float an=atan(q.y,q.x)+t*.4; float d=(a-1.15-1.25*pow(abs(cos(an*4.)),3.))*.7; put(r,mix(vec3(1.2,.34,.10),vec3(1.4,1.1,.55),smoothstep(0.,-1.2,d)),cov(d)); } }
 else if(k==37){ // rock that only a burst can break, one tile
  float n=fbm(p*1.2); vec3 c=mix(uRock.rgb,uAccent.rgb,.22)*(.55+.55*n); float ck=min(abs(noise(p*.55)-.5),abs(noise(p*.75+30.)-.5)); r=vec4(lit(c),1.)*step(par.x,.5); float cr=smoothstep(.045,.0,ck); r.rgb=mix(r.rgb,vec3(.02,.01,.03),cr*.9*r.a); r.rgb+=vec3(1.,.42,.12)*smoothstep(.02,.0,ck)*(.22+.16*sin(t*2.4+p.x*.5))*r.a; }
 else if(k==38){ float d=min(abs(mod(p.x,2.)-1.)-.26,abs(mod(p.y,4.)-2.)-.22); r=vec4(lit(vec3(.62,.58,.68)*(.75+.4*noise(p*3.))),1.)*cov(d); }
 else if(k==39){ // winter's own breath
  float n=noise(vec2(p.x*.16+t*7.,p.y*.55))*.6+noise(vec2(p.x*.42+t*13.,p.y*1.3))*.4; float st=smoothstep(.56,.80,n); r=vec4(vec3(.72,.90,1.15)*(st*.55+.07),st*.12); vec2 h=h22(floor(vec2(p.x*.7+t*15.,p.y*1.1))); r.rgb+=vec3(1.)*step(.955,h.x)*smoothstep(.35,.08,length(fract(vec2(p.x*.7+t*15.,p.y*1.1))-.5))*.8; }
 else if(k==40){ // a plate of ice on the water. par.x: 1 fresh .. 0 breaking
  float th=1.35*par.x+.25; float d=max(-q.y-.02,q.y-th+.35*noise(vec2(p.x*1.6,1.))); vec3 c=mix(vec3(.62,.78,.88),vec3(.30,.54,.76),q.y/1.5); float ck=abs(noise(p*vec2(1.1,1.8)+7.)-.5); c=mix(c,vec3(.12,.30,.48),smoothstep(.05,.0,ck)*(1.-par.x)*1.2); r=vec4(lit(c)*.9+c*.12,1.)*cov(d)*.94; }
 else if(k==41){ // shield. par: struck
  float a=length(q)-7.2; float an=atan(q.y,q.x); float sh=.5+.5*sin(an*6.+t*3.)*sin(an*4.-t*2.); r=vec4(vec3(.35,.68,1.)*.05*step(a,0.)*(1.+par.x),step(a,0.)*.05); put(r,mix(vec3(.42,.68,1.0),vec3(1.0),par.x*.6),cov(abs(a)-.16-.10*sh)*(.60+.40*sh)); r.rgb+=vec3(.16,.34,.66)*exp(-abs(a)*1.1)*(.30+par.x*.45); put(r,vec3(1.3),cov(length((q-vec2(-3.6,-4.2))*mat2(.8,.6,-.6,.8)*vec2(.55,1.4))-.5)*.75); }
 else if(k==42){ float tw=.5+.5*sin(q.y*3.2+q.x*2.); r=vec4(mix(vec3(.62,.40,.20),vec3(1.10,.82,.48),tw)*(.55+.6*(1.-abs(q.x))),1.)*smoothstep(1.,.75,abs(q.x)); }
 else if(k==43){ float a=length(q),R=par.x; float e=exp(-abs(a-R)*1.1)*(1.-par.y); r=vec4(vec3(1.35,.85,.35)*e+vec3(1.,.5,.15)*step(a,R)*.18*(1.-par.y),0.); }
 if(k==31){ float l=dot(r.rgb,vec3(.3,.5,.2)); r=vec4(vec3(.52,.68,1.)*l,r.a)*.42; }
 o=r; }";

    // ---- glow and final picture ----------------------------------------------------------------------------
    public const string DownFragment = @"#version 330
in vec2 uv; out vec4 o; uniform sampler2D tSrc; uniform vec4 uTexel; // w = 1: keep only what is bright
void main(){ vec2 c=vec2(uv.x,1.-uv.y),e=uTexel.xy; vec3 s=texture(tSrc,c).rgb*4.; s+=texture(tSrc,c+e).rgb+texture(tSrc,c-e).rgb+texture(tSrc,c+vec2(e.x,-e.y)).rgb+texture(tSrc,c+vec2(-e.x,e.y)).rgb; s/=8.; if(uTexel.w>.5){ s=min(s,vec3(4.)); float m=max(s.r,max(s.g,s.b)); s*=max(0.,m-.88)/max(m,.001); } o=vec4(s,1.); }";
    public const string UpFragment = @"#version 330
in vec2 uv; out vec4 o; uniform sampler2D tSrc; uniform vec4 uTexel;
void main(){ vec2 c=vec2(uv.x,1.-uv.y),e=uTexel.xy; vec3 s=texture(tSrc,c+vec2(e.x*2.,0.)).rgb+texture(tSrc,c-vec2(e.x*2.,0.)).rgb+texture(tSrc,c+vec2(0.,e.y*2.)).rgb+texture(tSrc,c-vec2(0.,e.y*2.)).rgb; s+=2.*(texture(tSrc,c+e).rgb+texture(tSrc,c-e).rgb+texture(tSrc,c+vec2(e.x,-e.y)).rgb+texture(tSrc,c+vec2(-e.x,e.y)).rgb); o=vec4(s/12.*uTexel.z,1.); }";
    public const string PostFragment = @"#version 330
in vec2 uv; out vec4 o; uniform sampler2D tSrc,tBloom,tGlyph,tNoise; uniform vec4 uPost,uSize,uSym; // uPost: fade, frost, time, glow. uSize: window. uSym: cell size, on, number of tones
vec3 soft(vec3 c){ return mix(c,.72+.28*(1.-exp(-(c-.72)/.28)),step(.72,c)); }
vec3 at(vec2 u){ u=clamp(u,.0005,.9995); vec2 c=vec2(u.x,1.-u.y); return soft(texture(tSrc,c).rgb+texture(tBloom,c).rgb*uPost.w); }
float sm(vec2 u){ vec2 p=u*256.,i=floor(p),f=p-i; f=f*f*(3.-2.*f); return texture(tNoise,(i+f+.5)/256.).r; }
float lum(vec3 c){ return dot(c,vec3(.32,.5,.18)); }
void main(){ vec3 c;
  if(uSym.z>.5){ // symbols: every cell shows one character, picked by how bright it is or by the edge running through it
    vec2 cell=uSym.xy/uSize.xy,id=floor(uv/cell),m=(id+.5)*cell; vec3 a=vec3(0.); for(int y=0;y<2;y++)for(int x=0;x<2;x++) a+=at(m+(vec2(x,y)-.5)*cell*.5); a*=.25;
    float l=lum(a),gx=lum(at(m+vec2(cell.x,0.)))-lum(at(m-vec2(cell.x,0.))),gy=lum(at(m+vec2(0.,cell.y)))-lum(at(m-vec2(0.,cell.y))),e=length(vec2(gx,gy)); float n=uSym.w,g=clamp(floor(pow(l,.62)*n),1.,n-1.);
    if(e>.20+l*.12){ float an=atan(gy,gx)/3.14159; if(an<0.) an+=1.; g=n+(an<.125||an>.875?0.:an<.375?1.:an<.625?2.:3.); }
    vec2 f=floor(uv*uSize.xy-id*uSym.xy); float ink=texelFetch(tGlyph,ivec2(g*uSym.x+f.x,f.y),0).r; float mx=max(a.r,max(a.g,a.b)); vec3 hi=a*min(1.,mx*1.75+min(.13,mx*1.5))/max(mx,.001); c=mix(a*.72+.004,hi,ink);
  } else { c=at(uv); c+=(texture(tNoise,gl_FragCoord.xy/256.+fract(uPost.z*7.3)).r-.5)*.010; }
  vec2 v=uv-.5; c*=1.-.42*smoothstep(.35,.95,length(v*vec2(1.05,1.15)));
  if(uPost.y>0.){ vec2 b=min(uv,1.-uv)*vec2(uSize.x/uSize.y,1.); float d=min(b.x,b.y),n=sm(uv*vec2(1.7,1.)*.05)*.45+sm(uv*vec2(1.7,1.)*.13+.3)*.30+sm(uv*vec2(1.7,1.)*.37+.6)*.25; float f=smoothstep(.17*uPost.y+.06,.0,d+(n-.5)*.11); c=mix(c,vec3(.62,.80,1.)*(.7+.5*n),f*uPost.y*.85); }
  o=vec4(c*uPost.x,1.); }";

    // ---- lettering and panels, in window pixels ----------------------------------------------------------------
    public const string UiVertex = @"#version 330
layout(location=0) in vec2 a; layout(location=1) in vec2 b; layout(location=2) in vec4 c; layout(location=3) in vec4 d; layout(location=4) in float t; uniform vec4 uSize;
out vec2 q; out vec4 col; flat out vec4 par; flat out float kind; void main(){ q=b; col=c; par=d; kind=t; gl_Position=vec4(a.x/uSize.x*2.-1.,1.-a.y/uSize.y*2.,0.,1.); }";
    public const string UiFragment = @"#version 330
in vec2 q; in vec4 col; flat in vec4 par; flat in float kind; out vec4 o; uniform sampler2D tFont;
void main(){ int k=int(kind+.5); float a;
  if(k==0) a=texture(tFont,q).r;
  else if(k==1){ vec2 d=abs(q)-par.xy+par.z; a=smoothstep(.75,-.75,length(max(d,0.))+min(max(d.x,d.y),0.)-par.z); }
  else if(k==2){ vec2 d=q/par.xy; a=max(0.,1.-dot(d,d)); a*=a; }
  else { float d=(abs(q.x)/par.x+abs(q.y)/par.y-1.)*par.x*.75; a=par.z>.5?smoothstep(.8,-.8,d):smoothstep(.8,-.8,abs(d+1.5)-1.0); }
  a*=col.a; o=vec4(col.rgb*a,a); }";
}
