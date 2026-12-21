package app.tactdeck.panel;
import android.app.Activity;
import android.content.Intent;
import android.content.SharedPreferences;
import android.os.*;
import android.view.*;
import android.webkit.*;
import android.widget.*;
import java.io.ByteArrayInputStream;

public class Panel extends Activity {
    private static final String BASE="http://127.0.0.1:39165/";
    private WebView web;
    private TextView notice;
    private HandCamera hands;
    private EnergyLog energy;
    private float requestedBrightness=-1f;
    private boolean reportHeat=true;
    private int systemHeat=-1,refreshHz=-1;
    private long coolSince=-1;
    private boolean guarded;
    private String lastReading="";
    private String playback="unavailable";
    private long playbackAt;
    private final Runnable monitor=new Runnable(){public void run(){
        if(!foreground||resting||isFinishing()||isDestroyed())return;
        sendHeat();
        reportDevice();
        if(SystemClock.elapsedRealtime()-playbackAt>=9000){
            playbackAt=SystemClock.elapsedRealtime();
            web.evaluateJavascript("window.dxeIndicators ? window.dxeIndicators() : []",
                v->{tools=v!=null&&v.matches("\\[[0-9,]*\\]")?v:"[]";});
            web.evaluateJavascript("(function(){var v=document.querySelector('#media video'),q=v&&v.getVideoPlaybackQuality&&v.getVideoPlaybackQuality();return v?[v.paused?0:1,q?q.totalVideoFrames:-1,q?q.droppedVideoFrames:-1,v.videoWidth,v.videoHeight]:[]})()",
                v->{playback=v!=null&&v.matches("\\[[-0-9,]*\\]")?v:"unavailable";});
        }
        h.postDelayed(this,3000);
    }};
    // Process time belongs to this Android process only. The WebView renderer runs separately.
    private long sampledCpu=-1,sampledAt=-1;
    private void reportDevice(){
        if(web==null||energy==null||hands==null)return;
        long now=SystemClock.elapsedRealtime(),cpu=android.os.Process.getElapsedCpuTime();
        long elapsed=now-sampledAt;
        int use=sampledAt<0||elapsed<900||elapsed>12000||cpu<sampledCpu?-1:
            (int)Math.min(1000,Math.round((cpu-sampledCpu)*1000.0/elapsed/Math.max(1,Runtime.getRuntime().availableProcessors())));
        sampledCpu=cpu;sampledAt=now;
        long free=-1,total=-1;
        try{
            android.app.ActivityManager.MemoryInfo info=new android.app.ActivityManager.MemoryInfo();
            ((android.app.ActivityManager)getSystemService(ACTIVITY_SERVICE)).getMemoryInfo(info);
            free=info.availMem/1048576;total=info.totalMem/1048576;
        }catch(RuntimeException ignored){}
        String values=free+","+total+","+energy.percent()+","+energy.batteryTenths()+","+use+","+
            hands.cameraActive()+","+guarded+","+systemHeat+","+refreshHz+","+memoryWarnings;
        web.evaluateJavascript("window.tdDevice && window.tdDevice("+values+")",null);
    }
    private String tools="[]";
    private void startMonitor(){
        h.removeCallbacks(monitor);
        if(foreground&&!resting)h.post(monitor);
    }
    private int memoryWarnings,lastPressure;
    @Override public void onTrimMemory(int level){
        super.onTrimMemory(level);
        lastPressure=level;
        if(level!=TRIM_MEMORY_UI_HIDDEN)memoryWarnings++;
        if(web!=null)web.evaluateJavascript("window.dxeTrim && window.dxeTrim()",null);
    }
    public void dump(String prefix,java.io.FileDescriptor fd,java.io.PrintWriter out,String[] args){
        if(args!=null && java.util.Arrays.asList(args).contains("dxe-energy")){
            if(energy!=null)energy.print(out);
            return;
        }
        if(args!=null && java.util.Arrays.asList(args).contains("dxe-performance")){
            if(hands!=null)out.println(hands.stats());
            Runtime vm=Runtime.getRuntime();
            out.println("pssKB="+android.os.Debug.getPss()+" heapKB="+((vm.totalMemory()-vm.freeMemory())/1024)
                +" nativeKB="+(android.os.Debug.getNativeHeapAllocatedSize()/1024)+" warnings="+memoryWarnings+" lastPressure="+lastPressure);
            out.println("ui[online,ribbon,dock,library,entries]="+tools);
            out.println("deviceSampleAgeMs="+(sampledAt<0?-1:SystemClock.elapsedRealtime()-sampledAt));
            out.println("displayHz="+refreshHz+" thermal="+systemHeat+" protection="+guarded+" active="+(foreground&&!resting));
            out.println("video[playing,frames,dropped,width,height]="+playback+" ageMs="+(SystemClock.elapsedRealtime()-playbackAt));
            return;
        }
        super.dump(prefix,fd,out,args);
    }
    private String session="";
    private boolean foreground=false, failure=true;
    private final Handler h=new Handler(Looper.getMainLooper());
    private final Runnable retry=new Runnable(){public void run(){if(foreground && failure) open();}};
    private void immersive(){
        getWindow().getDecorView().setSystemUiVisibility(5894);
    }
    public void onWindowFocusChanged(boolean focused){super.onWindowFocusChanged(focused);if(focused)immersive();else if(hands!=null)hands.suspend();}
    private boolean restoring;
    @Override public boolean dispatchTouchEvent(MotionEvent event){
        if(hands!=null&&event.getActionMasked()==MotionEvent.ACTION_DOWN)restoring=hands.touch();
        if(restoring){
            if(event.getActionMasked()==MotionEvent.ACTION_UP||event.getActionMasked()==MotionEvent.ACTION_CANCEL)restoring=false;
            return true;
        }
        return super.dispatchTouchEvent(event);
    }
    @Override public void onRequestPermissionsResult(int code,String[] names,int[] results){
        super.onRequestPermissionsResult(code,names,results);
        if(code==HandCamera.REQUEST&&hands!=null)hands.permission(results.length>0&&results[0]==android.content.pm.PackageManager.PERMISSION_GRANTED);
    }
    public void onCreate(Bundle state){
        super.onCreate(state);
        if(Build.VERSION.SDK_INT>=28){
            WindowManager.LayoutParams a=getWindow().getAttributes();
            a.layoutInDisplayCutoutMode=WindowManager.LayoutParams.LAYOUT_IN_DISPLAY_CUTOUT_MODE_SHORT_EDGES;
            getWindow().setAttributes(a);
        }
        FrameLayout root=new FrameLayout(this);
        web=new WebView(this);web.setBackgroundColor(0xff101216);
        notice=new TextView(this);
        notice.setGravity(Gravity.CENTER);notice.setTextColor(0xffd1fb62);
        notice.setTextSize(20);notice.setBackgroundColor(0xff101216);
        notice.setText("TaktDex\n\nПодключите USB и запустите TaktDex на ПК\n\nОткрыть рабочий стол  ›");
        notice.setOnClickListener(v->startActivity(new Intent(this,Home.class)));
        root.addView(web);root.addView(notice);setContentView(root);
        WebSettings ws=web.getSettings();
        hands=new HandCamera(this,web,root);
        ws.setUserAgentString(ws.getUserAgentString()+" DxEHands/2.0 DxEQuick/1");
        ws.setJavaScriptEnabled(true);
        ws.setDomStorageEnabled(true);
        ws.setAllowContentAccess(false);ws.setAllowFileAccess(false);
        ws.setCacheMode(WebSettings.LOAD_NO_CACHE);
        ws.setBlockNetworkImage(true);
        if(Build.VERSION.SDK_INT>=29){
            getWindow().getDecorView().setForceDarkAllowed(false);
            web.setForceDarkAllowed(false);ws.setForceDark(WebSettings.FORCE_DARK_OFF);
        }
        web.setOnLongClickListener(v->true);
        web.setWebViewClient(new WebViewClient(){
            public boolean shouldOverrideUrlLoading(WebView w,WebResourceRequest r){return !r.getUrl().toString().startsWith(BASE);}
            public WebResourceResponse shouldInterceptRequest(WebView w,WebResourceRequest r){
                if(r.getUrl().toString().startsWith(BASE))return null;
                return new WebResourceResponse("text/plain","utf-8",new ByteArrayInputStream(new byte[0]));
            }
            public void onReceivedError(WebView w,WebResourceRequest r,WebResourceError e){
                if(r.isForMainFrame())failed();
            }
            public void onReceivedHttpError(WebView w,WebResourceRequest r,WebResourceResponse e){
                if(r.isForMainFrame())failed();
            }
            public void onPageFinished(WebView w,String url){
                if(!failure&&url.startsWith(BASE)){notice.setVisibility(View.GONE);reportHeat=true;sendHeat();}
            }
        });
        web.setWebChromeClient(new WebChromeClient(){
            @Override public boolean onJsPrompt(WebView w,String url,String text,String value,JsPromptResult result){
                boolean allowed=foreground&&!resting&&!failure&&session.length()==48&&url!=null&&url.startsWith(BASE)&&
                    w==web&&text!=null&&text.length()<190&&text.startsWith("dxe-hand:");
                result.confirm(allowed&&hands.command(text.substring(9))?"ok":"off");
                return true;
            }
            public void onReceivedTitle(WebView w,String title){
                online(title);
            }
        });
        energy=new EnergyLog(this);energy.start();
        accept(getIntent());
    }
    private boolean resting=false;
    private final Runnable lost=new Runnable(){ public void run(){ if(foreground&&!resting) rest(); }};
    void thermalChanged(){
        reportHeat=true;
        if(!resting&&web!=null&&energy!=null){
            brightness(requestedBrightness);
            sendHeat();
        }
    }
    private void sendHeat(){
        if(energy==null||resting||web==null)return;
        if(Build.VERSION.SDK_INT>=29)try{
            systemHeat=((PowerManager)getSystemService(POWER_SERVICE)).getCurrentThermalStatus();
        }catch(RuntimeException ignored){systemHeat=-1;}
        try{refreshHz=Math.round(getWindowManager().getDefaultDisplay().getRefreshRate());}
        catch(RuntimeException ignored){refreshHz=-1;}
        int temp=energy.batteryTenths();
        long now=SystemClock.elapsedRealtime();
        boolean before=guarded;
        if(energy.isHot()||systemHeat>=4){guarded=true;coolSince=-1;}
        else if(guarded){
            if(systemHeat>=2||temp>=400||temp< -500)coolSince=-1;
            else if(coolSince<0)coolSince=now;
            else if(now-coolSince>=60000)guarded=false;
        }
        hands.heat(guarded||systemHeat>=3||temp>=425,systemHeat>=2||temp>=395);
        if(before!=guarded)brightness(requestedBrightness);
        int left=0,right=0;
        if(Build.VERSION.SDK_INT>=28){
            WindowInsets insets=web.getRootWindowInsets();
            DisplayCutout cut=insets==null?null:insets.getDisplayCutout();
            if(cut!=null){left=cut.getSafeInsetLeft();right=cut.getSafeInsetRight();}
        }
        String reading=guarded+","+temp+","+systemHeat+","+refreshHz+","+left+","+right;
        if(!reportHeat&&reading.equals(lastReading))return;
        web.evaluateJavascript("window.dxeThermal && window.dxeThermal("+reading+")",null);
        lastReading=reading;reportHeat=false;
    }
    private int presenceLevel=100;
    void dimForAbsence(int value){presenceLevel=value;brightness(requestedBrightness);}
    private void brightness(float fraction){
        requestedBrightness=fraction;
        if(presenceLevel<100){
            float base=fraction;
            if(base<0)base=android.provider.Settings.System.getInt(getContentResolver(),android.provider.Settings.System.SCREEN_BRIGHTNESS,110)/255f;
            base=Math.min(1f,Math.max(.015f,base));
            fraction=Math.min(base,Math.max(.015f,base*presenceLevel/100f));
        }
        if(guarded||(energy!=null&&energy.isHot()))fraction=fraction<0?.15f:Math.min(.15f,fraction);
        WindowManager.LayoutParams p=getWindow().getAttributes();
        if(Math.abs(p.screenBrightness-fraction)<0.001f)return;
        p.screenBrightness=fraction;getWindow().setAttributes(p);
    }
    private void rest(){
        if(resting)return;
        hands.suspend();resting=true;failure=false;energy.link(2);h.removeCallbacks(monitor);
        h.removeCallbacks(retry);h.removeCallbacks(lost);
        web.setKeepScreenOn(false);
        web.evaluateJavascript("window.dxeStandby && window.dxeStandby()",null);
        web.onPause();web.setVisibility(View.INVISIBLE);notice.setVisibility(View.GONE);
        getWindow().getDecorView().setBackgroundColor(0xff000000);
        if(Build.VERSION.SDK_INT>=27){setTurnScreenOn(false);setShowWhenLocked(false);}
        brightness(.01f);
    }
    private void requestWake(){
        android.app.KeyguardManager km=(android.app.KeyguardManager)getSystemService(KEYGUARD_SERVICE);
        if(Build.VERSION.SDK_INT>=27){
            setTurnScreenOn(true);
            if(!km.isKeyguardSecure())setShowWhenLocked(true);
        }else getWindow().addFlags(WindowManager.LayoutParams.FLAG_TURN_SCREEN_ON);
        h.postDelayed(()->{
            if(resting||isFinishing()||isDestroyed())return;
            if(foreground&&km.isKeyguardLocked()&&!km.isKeyguardSecure()){
                try{km.requestDismissKeyguard(this,null);}catch(RuntimeException ignored){}
            }
            if(Build.VERSION.SDK_INT>=27)setTurnScreenOn(false);
            else getWindow().clearFlags(WindowManager.LayoutParams.FLAG_TURN_SCREEN_ON);
        },650);
    }
    private void online(String title){
        if(resting||title==null)return;
        if("DxE Standby".equals(title)){rest();return;}
        if("DxE Disconnected".equals(title)){energy.link(0);return;}
        // The panel publishes a fresh title only after a successful authenticated state poll.
        String[] parts=title.split(" ");
        boolean heartbeat=title.matches("TactDeck Online [0-6][0-3][0-4] [0-9]{1,3} (15|30|60) [01]");
        boolean styled=heartbeat||title.matches("TactDeck Online [0-6][0-3][0-4]");
        web.setKeepScreenOn(styled||"TactDeck Online".equals(title));
        if(!styled)return;
        energy.link(1);sendHeat();
        h.removeCallbacks(lost);
        if(heartbeat){
            brightness(Math.min(100,Math.max(3,Integer.parseInt(parts[3])))/100f);
            h.postDelayed(lost,Integer.parseInt(parts[4])*1000L);
        }else brightness(-1f);
        String key=parts[2];
        SharedPreferences prefs=getSharedPreferences("local",0);
        if(!key.equals(prefs.getString("look","")))prefs.edit().putString("look",key).apply();
    }
    private void failed(){
        hands.suspend();
        if(resting)return;
        energy.link(0);failure=true;notice.setVisibility(View.VISIBLE);web.setKeepScreenOn(false);
        h.removeCallbacks(retry);if(foreground)h.postDelayed(retry,2500);
    }
    private void accept(Intent intent){
        String key=intent.getStringExtra("session");
        SharedPreferences p=getSharedPreferences("local",0);
        if(intent.getBooleanExtra("rest",false)){
            if(key!=null&&key.length()==48&&key.equals(p.getString("session","")))rest();
            return;
        }
        resting=false;h.removeCallbacks(lost);brightness(-1f);
        web.setVisibility(View.VISIBLE);
        if(foreground)web.onResume();
        if(intent.getBooleanExtra("monitor_wake",false))requestWake();
        if(key!=null&&key.matches("[a-f0-9]{48}"))p.edit().putString("session",key).apply();
        session=p.getString("session","");setIntent(new Intent());failure=true;
        if(foreground){open();startMonitor();}
    }
    private void open(){
        h.removeCallbacks(retry);
        if(resting||session.length()!=48)return;
        failure=false;reportHeat=true;
        hands.suspend();web.loadUrl(BASE+"?launch="+SystemClock.elapsedRealtime()+"#"+session);
    }
    protected void onResume(){super.onResume();foreground=true;immersive();if(!resting){web.onResume();if(failure)open();startMonitor();}}
    protected void onPause(){hands.suspend();foreground=false;h.removeCallbacks(monitor);h.removeCallbacks(retry);web.evaluateJavascript("window.dxeConceal && window.dxeConceal()",null);web.onPause();super.onPause();}
    protected void onNewIntent(Intent i){super.onNewIntent(i);accept(i);}
    protected void onDestroy(){if(hands!=null)hands.suspend();if(energy!=null)energy.stop();h.removeCallbacksAndMessages(null);web.destroy();super.onDestroy();}
}
