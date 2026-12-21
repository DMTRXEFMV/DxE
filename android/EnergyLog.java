package app.tactdeck.panel;
import android.content.*;
import android.os.*;
import java.util.ArrayDeque;
import java.io.PrintWriter;

// Only the existing activity registers this receiver. No service, alarm or wake lock.
final class EnergyLog extends BroadcastReceiver {
    private final Panel panel;
    private final PowerManager power;
    private final SharedPreferences store;
    private final ArrayDeque<String> records=new ArrayDeque<>();
    private int level=-1,temp=-1000,plug=-1,link=0;
    private int prevLevel=-1,prevPlug=-1,prevLink=-1,prevScreen=-1,prevTemp=-1000;
    private long written,elapsed;
    private boolean hot,registered,continuous;
    private static final long WEEK=604800L;
    private static final int CAP=1152;
    EnergyLog(Panel panel){
        this.panel=panel;
        power=(PowerManager)panel.getSystemService(Context.POWER_SERVICE);
        store=panel.getSharedPreferences("power-history",Context.MODE_PRIVATE);
        for(String row:store.getString("v1","").split("\n")){
            if(row.length()<72 && row.matches("[0-9]{10}(\\|-?[0-9]{1,4}){6}"))records.addLast(row);
        }
    }
    void start(){
        IntentFilter events=new IntentFilter(Intent.ACTION_BATTERY_CHANGED);
        events.addAction(Intent.ACTION_POWER_CONNECTED);
        events.addAction(Intent.ACTION_POWER_DISCONNECTED);
        events.addAction(Intent.ACTION_SCREEN_OFF);
        events.addAction(Intent.ACTION_SCREEN_ON);
        Intent battery=panel.registerReceiver(this,events);
        registered=true;
        if(battery!=null)onReceive(panel,battery);
    }
    void stop(){
        link(0);
        if(registered)panel.unregisterReceiver(this);
        registered=false;
    }
    boolean isHot(){return hot;}
    int percent(){return level;}
    int batteryTenths(){return temp;}
    void link(int state){
        if(link==state)return;
        link=state;sample();
    }
    public void onReceive(Context c,Intent intent){
        String action=intent.getAction();
        if(Intent.ACTION_BATTERY_CHANGED.equals(action)){
            int v=intent.getIntExtra(BatteryManager.EXTRA_LEVEL,-1);
            int scale=intent.getIntExtra(BatteryManager.EXTRA_SCALE,0);
            level=v>=0&&scale>0&&v<=scale?Math.round(v*100f/scale):-1;
            temp=intent.getIntExtra(BatteryManager.EXTRA_TEMPERATURE,-1000);
            plug=intent.getIntExtra(BatteryManager.EXTRA_PLUGGED,-1);
            if(temp>=-500&&temp<=1100){
                boolean next=temp>=420||(hot&&temp>=400);
                if(next!=hot){hot=next;panel.thermalChanged();}
            }else temp=-1000;
        }else if(Intent.ACTION_POWER_DISCONNECTED.equals(action))plug=0;
        else if(Intent.ACTION_POWER_CONNECTED.equals(action)&&plug<=0)plug=15;
        sample();
    }
    private void sample(){
        long now=System.currentTimeMillis()/1000,up=SystemClock.elapsedRealtime()/1000;
        int screen=power.isInteractive()?1:0;
        boolean gap=!continuous||Math.abs((now-written)-(up-elapsed))>120;
        boolean changed=link!=prevLink||level!=prevLevel||plug!=prevPlug||screen!=prevScreen;
        if(!gap&&!changed&&now-written<900&&Math.abs(temp-prevTemp)<10
            &&(temp>=420)==(prevTemp>=420)&&(temp>=400)==(prevTemp>=400))return;
        if(!records.isEmpty()&&Long.parseLong(records.getLast().substring(0,10))>now)records.clear();
        records.addLast(now+"|"+level+"|"+temp+"|"+plug+"|"+screen+"|"+link+"|"+(gap?0:1));
        while(records.size()>CAP||Long.parseLong(records.getFirst().substring(0,10))<now-WEEK)records.removeFirst();
        written=now;elapsed=up;continuous=true;
        prevLevel=level;prevTemp=temp;prevLink=link;prevPlug=plug;prevScreen=screen;
        StringBuilder rows=new StringBuilder();
        for(String row:records)rows.append(row).append('\n');
        store.edit().putString("v1",rows.toString()).apply();
    }
    // Called by Android's activity dump, only for the explicit shell diagnostic request.
    void print(PrintWriter out){
        sample();
        for(String row:records)out.println("DXE25|"+row);
    }
}
