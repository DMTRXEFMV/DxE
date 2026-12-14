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
                boolean styled=title!=null && title.matches("TactDeck Online [0-6][0-3][0-4]");
                web.setKeepScreenOn(styled||"TactDeck Online".equals(title));
                if(styled){
                    String key=title.substring(title.length()-3);
                    SharedPreferences prefs=getSharedPreferences("local",0);
                    if(!key.equals(prefs.getString("look","")))prefs.edit().putString("look",key).apply();
                }
            }
        });
        accept(getIntent());
    }
    private void failed(){
        failure=true;notice.setVisibility(View.VISIBLE);web.setKeepScreenOn(false);
        h.removeCallbacks(retry);if(foreground)h.postDelayed(retry,2500);
    }
    private void accept(Intent intent){
        String key=intent.getStringExtra("session");
        SharedPreferences p=getSharedPreferences("local",0);
        if(key!=null&&key.matches("[a-f0-9]{48}"))p.edit().putString("session",key).apply();
        session=p.getString("session","");setIntent(new Intent());failure=true;
        if(foreground)open();
    }
    private void open(){
        h.removeCallbacks(retry);
        if(session.length()!=48)return;
        failure=false;
        web.loadUrl(BASE+"?launch="+SystemClock.elapsedRealtime()+"#"+session);
    }
    protected void onResume(){super.onResume();foreground=true;immersive();web.onResume();if(failure)open();}
    protected void onPause(){foreground=false;h.removeCallbacks(retry);web.onPause();super.onPause();}
    protected void onNewIntent(Intent i){super.onNewIntent(i);accept(i);}
    protected void onDestroy(){h.removeCallbacksAndMessages(null);web.destroy();super.onDestroy();}
}
