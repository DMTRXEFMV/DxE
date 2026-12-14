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
    private static final int BG=0xff0d111c, TILE=0xff1c2333, WHITE=0xfff4f6ff;
    private static final int MINT=0xff9af2db, GRAY=0xffb3bdd3, DARK=0xff112220;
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
        t.setText(s);t.setTextColor(color);t.setTextSize(size);t.setGravity(Gravity.CENTER);
        t.setSingleLine(true);t.setHorizontallyScrolling(false);t.setEllipsize(TextUtils.TruncateAt.END);
        t.setIncludeFontPadding(false);
        return t;
    }
    private TextClock clock(String format,int size,int color){
        TextClock t=new TextClock(this);
        t.setFormat12Hour(format);t.setFormat24Hour(format);
        t.setIncludeFontPadding(false);t.setGravity(Gravity.CENTER_VERTICAL|Gravity.START);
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
        TextView logo=label("D×E",20,WHITE);
        logo.setTypeface(Typeface.DEFAULT_BOLD);strip.addView(logo,box(WRAP,MATCH,0));
        power=label("",15,MINT);power.setGravity(Gravity.END|Gravity.CENTER_VERTICAL);
        strip.addView(power,box(0,MATCH,1));
        TextClock time=clock("HH:mm",76,WHITE);
        time.setLetterSpacing(-0.04f);
        side.addView(new Space(this),box(MATCH,0,1));
        side.addView(time,box(MATCH,0,5));
        side.addView(clock("EEE, d MMMM",16,GRAY),box(MATCH,dp(25),0));
        side.addView(new Space(this),box(MATCH,0,2));
        TextView panel=label("Панель D×E   ›",16,DARK);
        panel.setTypeface(Typeface.DEFAULT_BOLD);
        action(panel,MINT,v->launch(new Intent(this,Panel.class)));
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
        previous=label("‹",29,MINT);next=label("›",29,MINT);count=label("",14,GRAY);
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
