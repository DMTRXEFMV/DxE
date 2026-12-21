package app.tactdeck.panel;

import android.app.Activity;
import android.content.*;
import android.content.pm.*;
import android.graphics.*;
import android.graphics.drawable.*;
import android.os.*;
import android.provider.Settings;
import android.text.TextUtils;
import android.util.TypedValue;
import android.view.*;
import android.widget.*;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.List;

// Independent of the USB session. No WebView, polling, or network requests on the home screen.
public final class Home extends Activity {
    private static final int MATCH=-1, WRAP=-2;
    private static final int BG=0xff101216, TILE=0xff1a1d21, WHITE=0xfff4f6ff;
    private static final int GRAY=0xffbcc1c8, DARK=0xff111414;
    private static final int[] COLORS={0xffa6f1d8,0xffc7acff,0xffffb260,0xffd1fb62,0xff89caff,0xffff98b2,0xffececf3};
    private int accent;
    private String look;
    private Typeface ui, digits;
    private String style(){
        String s=getSharedPreferences("local",0).getString("look","300");
        return s.matches("[0-6][0-3][0-4]")?s:"300";
    }
    private Typeface face(String file){return Typeface.createFromAsset(getAssets(),file+".ttf");}
    private final class SegmentTime extends TextClock {
        final Paint p=new Paint(Paint.ANTI_ALIAS_FLAG);
        final int[] masks={63,6,91,79,102,109,125,7,127,111};
        SegmentTime(){super(Home.this);}
        protected void onDraw(Canvas c){
            String str=getText().toString();
            float k=Math.min(getWidth()/148f,getHeight()/58f);
            c.save();c.translate((getWidth()-148*k)/2,(getHeight()-54*k)/2);c.scale(k,k);
            p.setColor(accent);p.setStrokeWidth(4.5f);p.setStrokeCap(Paint.Cap.ROUND);
            for(char a:str.toCharArray()){
                if(a==':'){c.drawCircle(5,16,2.4f,p);c.drawCircle(5,38,2.4f,p);c.translate(12,0);continue;}
                int n=Character.digit(a,10);if(n<0)continue;int m=masks[n];
                if((m&1)>0)c.drawLine(6,3,23,3,p);
                if((m&2)>0)c.drawLine(26,7,26,23,p);
                if((m&4)>0)c.drawLine(26,31,26,47,p);
                if((m&8)>0)c.drawLine(6,51,23,51,p);
                if((m&16)>0)c.drawLine(3,31,3,47,p);
                if((m&32)>0)c.drawLine(3,7,3,23,p);
                if((m&64)>0)c.drawLine(6,27,23,27,p);
                c.translate(34,0);
            }
            c.restore();
        }
    }
    private static final List<String> FIRST=Arrays.asList(
        "com.android.settings","com.mi.android.globalFileexplorer","com.android.deskclock",
        "com.android.camera","com.miui.gallery","com.android.chrome","com.android.vending",
        "com.android.providers.downloads.ui"
    );
    private final List<ResolveInfo> apps=new ArrayList<>();
    private TextView power, count, previous, next;
    private LinearLayout grid;
    private int page, columns, pages;
    private boolean dirty=true;
    private float downX,downY;

    private int dp(int n){return Math.round(n*getResources().getDisplayMetrics().density);}
    private LinearLayout.LayoutParams box(int w,int h,float weight){
        return new LinearLayout.LayoutParams(w,h,weight);
    }
    private LinearLayout layout(boolean vertical){
        LinearLayout l=new LinearLayout(this);
        l.setOrientation(vertical?LinearLayout.VERTICAL:LinearLayout.HORIZONTAL);
        l.setGravity(Gravity.CENTER);
        return l;
    }
    private TextView label(String s,int size,int color){
        TextView t=new TextView(this);
        t.setTypeface(ui);t.setText(s);t.setTextColor(color);t.setTextSize(size);t.setGravity(Gravity.CENTER);
        t.setSingleLine(true);t.setHorizontallyScrolling(false);t.setEllipsize(TextUtils.TruncateAt.END);
        t.setIncludeFontPadding(false);
        return t;
    }
    private TextClock clock(String format,int size,int color){
        boolean time=format.equals("HH:mm");
        TextClock t=time&&look.charAt(2)=='3'?new SegmentTime():new TextClock(this);
        t.setTypeface(time?digits:ui);
        t.setFormat12Hour(format);t.setFormat24Hour(format);
        t.setIncludeFontPadding(false);t.setGravity(Gravity.CENTER);
        t.setTextColor(color);t.setSingleLine(true);t.setHorizontallyScrolling(false);
        t.setAutoSizeTextTypeUniformWithConfiguration(11,size,1,TypedValue.COMPLEX_UNIT_SP);
        return t;
    }
    private GradientDrawable rounded(int color){
        GradientDrawable bg=new GradientDrawable();
        bg.setColor(color);bg.setCornerRadius(dp(15));return bg;
    }
    private void action(View v,int color,View.OnClickListener tap){
        StateListDrawable style=new StateListDrawable();
        style.addState(new int[]{android.R.attr.state_pressed},rounded(0xff64748d));
        style.addState(new int[]{android.R.attr.state_focused},rounded(0xff415368));
        style.addState(new int[0],rounded(color));v.setBackground(style);
        v.setFocusable(true);v.setOnClickListener(tap);
    }
    private void launch(Intent i){
        try{startActivity(i);}
        catch(ActivityNotFoundException|SecurityException ex){
            Toast.makeText(this,"Приложение недоступно",Toast.LENGTH_SHORT).show();
            dirty=true;
        }
    }
    private void selectHome(){
        Intent i=new Intent(Settings.ACTION_HOME_SETTINGS);
        if(i.resolveActivity(getPackageManager())==null)i=new Intent(Settings.ACTION_SETTINGS);
        launch(i);
    }
    private int priority(ResolveInfo item){
        int pos=FIRST.indexOf(item.activityInfo.packageName);
        return pos==-1?FIRST.size():pos;
    }
    private void refresh(){
        PackageManager pm=getPackageManager();
        Intent query=new Intent(Intent.ACTION_MAIN).addCategory(Intent.CATEGORY_LAUNCHER);
        apps.clear();
        for(ResolveInfo r:pm.queryIntentActivities(query,0)){
            ActivityInfo info=r.activityInfo;
            if(info!=null&&info.exported&&!getPackageName().equals(info.packageName))apps.add(r);
        }
        ResolveInfo.DisplayNameComparator byName=new ResolveInfo.DisplayNameComparator(pm);
        apps.sort((a,b)->{
            int order=priority(a)-priority(b);
            return order!=0?order:byName.compare(a,b);
        });
        pages=Math.max(1,(apps.size()+columns*2-1)/(columns*2));
        dirty=false;showPage(Math.min(page,pages-1));
    }
    private void showPage(int index){
        page=(index+pages)%pages;
        count.setText((page+1)+"  /  "+pages);
        previous.setVisibility(pages>1?View.VISIBLE:View.INVISIBLE);
        next.setVisibility(previous.getVisibility());
        grid.removeAllViews();
        PackageManager pm=getPackageManager();
        for(int y=0;y<2;y++){
            LinearLayout row=layout(false);grid.addView(row,box(MATCH,0,1));
            for(int x=0;x<columns;x++){
                int n=(page*2+y)*columns+x;
                LinearLayout tile=layout(true);
                LinearLayout.LayoutParams cell=box(0,MATCH,1);
                cell.setMargins(dp(4),dp(4),dp(4),dp(4));
                row.addView(tile,cell);
                if(n>=apps.size())continue;
                ResolveInfo item=apps.get(n);
                ComponentName component=new ComponentName(item.activityInfo.packageName,item.activityInfo.name);
                String name=item.loadLabel(pm).toString();
                tile.setContentDescription(name);
                tile.setPadding(dp(6),dp(9),dp(6),dp(9));
                action(tile,TILE,v->launch(Intent.makeMainActivity(component)));
                ImageView icon=new ImageView(this);
                icon.setImageDrawable(item.loadIcon(pm));
                icon.setScaleType(ImageView.ScaleType.FIT_CENTER);
                icon.setPadding(0,0,0,dp(4));
                tile.addView(icon,box(dp(49),0,1));
                TextView text=label(name,14,WHITE);
                text.setAutoSizeTextTypeUniformWithConfiguration(10,14,1,TypedValue.COMPLEX_UNIT_SP);
                tile.addView(text,box(MATCH,dp(22),0));
            }
        }
    }
    private final BroadcastReceiver battery=new BroadcastReceiver(){
        public void onReceive(Context c,Intent i){
            int level=i.getIntExtra(BatteryManager.EXTRA_LEVEL,-1);
            int scale=i.getIntExtra(BatteryManager.EXTRA_SCALE,100);
            boolean charging=i.getIntExtra(BatteryManager.EXTRA_PLUGGED,0)!=0;
            power.setText(level<0||scale<=0?"":(charging?"↯  ":"")+Math.round(level*100f/scale)+"%");
        }
    };
    private final BroadcastReceiver packages=new BroadcastReceiver(){
        public void onReceive(Context c,Intent i){
            dirty=true;if(hasWindowFocus())refresh();
        }
    };
    @Override public void onCreate(Bundle state){
        super.onCreate(state);
        look=style();accent=COLORS[look.charAt(0)-'0'];
        ui=face(new String[]{"Manrope","Exo2","RobotoCondensed","JetBrainsMono"}[look.charAt(1)-'0']);
        digits=face(new String[]{"JetBrainsMono","Manrope","Orbitron","JetBrainsMono","Exo2"}[look.charAt(2)-'0']);
        getWindow().addFlags(WindowManager.LayoutParams.FLAG_FULLSCREEN);
        getWindow().setNavigationBarColor(BG);
        if(Build.VERSION.SDK_INT>=29)getWindow().getDecorView().setForceDarkAllowed(false);
        columns=getResources().getConfiguration().screenWidthDp>=595?4:3;
        boolean shortScreen=getResources().getConfiguration().screenHeightDp<290;
        LinearLayout root=layout(false);
        root.setBackgroundColor(BG);root.setPadding(dp(16),dp(10),dp(12),dp(12));
        LinearLayout side=layout(true);
        side.setPadding(0,dp(4),dp(16),dp(4));root.addView(side,box(0,MATCH,32));
        LinearLayout strip=layout(false);side.addView(strip,box(MATCH,dp(36),0));
        ImageView mark=new ImageView(this);
        mark.setImageDrawable(getApplicationInfo().loadIcon(getPackageManager()));
        mark.setPadding(0,0,dp(7),0);strip.addView(mark,box(dp(38),dp(31),0));
        TextView logo=label("TaktDex",17,WHITE);
        logo.setTypeface(ui,Typeface.BOLD);strip.addView(logo,box(WRAP,MATCH,0));
        power=label("",15,accent);power.setGravity(Gravity.END|Gravity.CENTER_VERTICAL);
        strip.addView(power,box(0,MATCH,1));
        TextClock time=clock("HH:mm",76,WHITE);
        time.setLetterSpacing(-0.04f);
        side.addView(new Space(this),box(MATCH,0,1));
        side.addView(time,box(MATCH,0,5));
        side.addView(clock("EEE, d MMMM",16,GRAY),box(MATCH,dp(25),0));
        side.addView(new Space(this),box(MATCH,0,2));
        TextView panel=label("Панель TaktDex   ›",16,DARK);
        panel.setTypeface(ui,Typeface.BOLD);
        action(panel,accent,v->launch(new Intent(this,Panel.class)));
        side.addView(panel,box(MATCH,dp(shortScreen?42:52),0));
        side.addView(new Space(this),box(MATCH,dp(8),0));
        TextView chooser=label("Сменить рабочий стол",13,GRAY);
        chooser.setAutoSizeTextTypeUniformWithConfiguration(10,13,1,TypedValue.COMPLEX_UNIT_SP);
        action(chooser,TILE,v->selectHome());
        side.addView(chooser,box(MATCH,dp(shortScreen?40:46),0));

        LinearLayout right=layout(true);root.addView(right,box(0,MATCH,68));
        LinearLayout bar=layout(false);bar.setPadding(dp(5),0,dp(4),dp(4));
        right.addView(bar,box(MATCH,dp(51),0));
        TextView title=label("Приложения",17,WHITE);
        title.setGravity(Gravity.START|Gravity.CENTER_VERTICAL);
        bar.addView(title,box(0,MATCH,1));
        previous=label("‹",29,accent);next=label("›",29,accent);count=label("",14,GRAY);
        previous.setContentDescription("Предыдущая страница");next.setContentDescription("Следующая страница");
        action(previous,TILE,v->showPage(page-1));action(next,TILE,v->showPage(page+1));
        bar.addView(previous,box(dp(48),MATCH,0));bar.addView(count,box(dp(62),MATCH,0));
        bar.addView(next,box(dp(48),MATCH,0));
        grid=layout(true);right.addView(grid,box(MATCH,0,1));
        setContentView(root);
        IntentFilter filter=new IntentFilter();
        filter.addAction(Intent.ACTION_PACKAGE_ADDED);filter.addAction(Intent.ACTION_PACKAGE_REMOVED);
        filter.addAction(Intent.ACTION_PACKAGE_CHANGED);filter.addDataScheme("package");
        registerReceiver(packages,filter);
    }
    @Override protected void onStart(){
        super.onStart();
        if(!style().equals(look))recreate();
        registerReceiver(battery,new IntentFilter(Intent.ACTION_BATTERY_CHANGED));
        if(dirty)refresh();
    }
    @Override protected void onStop(){unregisterReceiver(battery);super.onStop();}
    @Override protected void onDestroy(){unregisterReceiver(packages);super.onDestroy();}
    @Override public void onWindowFocusChanged(boolean focused){
        super.onWindowFocusChanged(focused);
        if(focused&&dirty&&grid!=null)refresh();
    }
    @Override public boolean dispatchTouchEvent(MotionEvent event){
        if(event.getActionMasked()==MotionEvent.ACTION_DOWN){
            downX=event.getX();downY=event.getY();
        }else if(event.getActionMasked()==MotionEvent.ACTION_UP&&pages>1){
            float delta=event.getX()-downX;
            if(Math.abs(delta)>dp(55)&&Math.abs(delta)>Math.abs(event.getY()-downY)*1.5f){
                MotionEvent cancel=MotionEvent.obtain(event);cancel.setAction(MotionEvent.ACTION_CANCEL);
                super.dispatchTouchEvent(cancel);cancel.recycle();
                showPage(page+(delta<0?1:-1));return true;
            }
        }
        return super.dispatchTouchEvent(event);
    }
    @Override public void onBackPressed(){if(page!=0)showPage(0);}
}
