package app.tactdeck.panel;

/** Pure monotonic state machine. A prediction by itself never triggers a command. */
final class HandGate {
    private static final String[] POSES={"v","fist","index","thumb"};
    private long started,armed,ignoreUntil,empty=-1,previous=-1;
    private String candidate="";
    private float anchorX,anchorY;
    private int frames;
    HandSettings settings=new HandSettings();
    long due,elapsed;
    int target;
    static int index(String pose){
        for(int i=0;i<POSES.length;i++)if(POSES[i].equals(pose))return i;
        return -1;
    }
    // Skip a crop that would delay the final full-frame verification.
    static boolean waitFull(long due,long at){return due>at&&due-at<=140;}
    static boolean track(long due,long at){return due-at>140;}
    void clear(long t){release=false;empty=-1;previous=-1;cancel(t);}
    private boolean release;
    int progress;
    String hint="none";
    boolean ready(){return armed>0;}
    void cancel(long t){
        reset();ignoreUntil=Math.max(ignoreUntil,t+350);
    }
    private void reset(){armed=started=due=frames=progress=0;candidate="";hint="none";}
    private int fire(int action,long t){
        elapsed=t-started;reset();release=true;empty=-1;ignoreUntil=t+settings.repeat;hint="done";return action;
    }
    int step(String pose,float x,float y,long t,boolean direct,boolean verified){
        if(t<=previous)return -1;
        if(t-previous>850){reset();empty=-1;}
        previous=t;
        if(release){
            if(!pose.equals("none"))empty=-1;
            else if(empty<0)empty=t;
            if(empty<0||t-empty<settings.empty||t<ignoreUntil){hint="release";return -1;}
            release=false;
        }
        if(t<ignoreUntil){hint="touch";return -1;}
        if(ready()&&(started==0?t-armed:started-armed)>2000){reset();hint="timeout";return -1;}
        int k=index(pose);
        boolean palm=pose.equals("palm");
        if(direct&&palm){reset();hint="show";return -1;}
        if(!palm&&k<0&&!pose.equals("other")){reset();hint=pose;return -1;}
        if(ready()&&Math.hypot(anchorX-x,anchorY-y)>.28){reset();hint="moved";return -1;}
        if((ready()&&k<0)||(!ready()&&!palm&&(!direct||k<0))){
            candidate="";started=due=0;frames=0;progress=0;hint=ready()?"armed":"show";return -1;
        }
        if(!candidate.equals(pose)){
            if(!verified){reset();hint="none";return -1;}
            candidate=pose;started=t;frames=0;
            if(!ready()){anchorX=x;anchorY=y;}
        }
        if(!ready()&&Math.hypot(anchorX-x,anchorY-y)>settings.motion/1000f){reset();hint="moved";return -1;}
        frames++;hint=pose;
        target=palm?400:settings.hold[k];due=started+target;
        progress=(int)Math.max(1,Math.min(99,(t-started)*100/target));
        if(t-started<target||frames<2)return -1;
        // A crop may contribute to a hold, never to the final two-hand check.
        if(!verified)return -1;
        if(palm){
            armed=t;started=due=0;hint="armed";candidate="";progress=100;
            return -1;
        }
        return fire(k,t);
    }
}
