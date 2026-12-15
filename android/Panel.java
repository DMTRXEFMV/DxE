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
    private EnergyLog energy;
    private float requestedBrightness=-1f;
    private boolean reportHeat=true;
    public void dump(String prefix,java.io.FileDescriptor fd,java.io.PrintWriter out,String[] args){
        if(args!=null && java.util.Arrays.asList(args).contains("dxe-energy")){
            if(energy!=null)energy.print(out);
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
    public void onWindowFocusChanged(boolean focused){super.onWindowFocusChanged(focused);if(focused)immersive();}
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
        notice.setText("D×E\n\nПодключите USB и запустите D×E на ПК\n\nОткрыть рабочий стол  ›");
        notice.setOnClickListener(v->startActivity(new Intent(this,Home.class)));
        root.addView(web);root.addView(notice);setContentView(root);
        WebSettings ws=web.getSettings();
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
                if(!failure&&url.startsWith(BASE))notice.setVisibility(View.GONE);
            }
        });
        web.setWebChromeClient(new WebChromeClient(){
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
        if(!reportHeat||energy==null)return;
        web.evaluateJavascript("window.dxeThermal && window.dxeThermal("+energy.isHot()+")",null);
        reportHeat=false;
    }
    private void brightness(float fraction){
        requestedBrightness=fraction;
        if(energy!=null&&energy.isHot())fraction=fraction<0?.15f:Math.min(.15f,fraction);
        WindowManager.LayoutParams p=getWindow().getAttributes();
        if(Math.abs(p.screenBrightness-fraction)<0.001f)return;
        p.screenBrightness=fraction;getWindow().setAttributes(p);
    }
    private void rest(){
        if(resting)return;
        resting=true;failure=false;energy.link(2);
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
        if(foreground)open();
    }
    private void open(){
        h.removeCallbacks(retry);
        if(resting||session.length()!=48)return;
        failure=false;reportHeat=true;
        web.loadUrl(BASE+"?launch="+SystemClock.elapsedRealtime()+"#"+session);
    }
    protected void onResume(){super.onResume();foreground=true;immersive();if(!resting){web.onResume();if(failure)open();}}
    protected void onPause(){foreground=false;h.removeCallbacks(retry);web.onPause();super.onPause();}
    protected void onNewIntent(Intent i){super.onNewIntent(i);accept(i);}
    protected void onDestroy(){if(energy!=null)energy.stop();h.removeCallbacksAndMessages(null);web.destroy();super.onDestroy();}
}
