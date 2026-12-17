package app.tactdeck.panel;

/** Pure monotonic state machine. A prediction by itself never triggers a command. */
final class HandGate {
    private static final String[] POSES={"v","fist","index","thumb"};
    private long started,armed,ignoreUntil,empty=-1,previous=-1;
    private String candidate="";
    private float anchorX,anchorY;
    private int frames;
    private boolean release;
    int progress;
    String hint="none";
    boolean ready(){return armed>0;}
    void cancel(long t){
        reset();ignoreUntil=t+700;
    }
    private void reset(){armed=started=frames=progress=0;candidate="";hint="none";}
    private int fire(int action,long t){
        reset();release=true;empty=-1;ignoreUntil=t+1500;hint="done";return action;
    }
    int step(String pose,float x,float y,long t,boolean direct,boolean verified){
        if(t<=previous)return -1;
        if(t-previous>850){reset();empty=-1;}
        previous=t;
        if(release){
            if(!pose.equals("none"))empty=-1;
            else if(empty<0)empty=t;
            if(empty<0||t-empty<500||t<ignoreUntil){hint="release";return -1;}
            release=false;
        }
        if(t<ignoreUntil){hint="touch";return -1;}
        if(ready()&&t-armed>2000){reset();hint="timeout";return -1;}
        int k=-1;
        for(int i=0;i<POSES.length;i++)if(POSES[i].equals(pose))k=i;
        boolean palm=pose.equals("palm");
        if(direct&&palm){reset();hint="show";return -1;}
        if(!palm&&k<0&&!pose.equals("other")){reset();hint=pose;return -1;}
        if(ready()&&Math.hypot(anchorX-x,anchorY-y)>.28){reset();hint="moved";return -1;}
        if((ready()&&k<0)||(!ready()&&!palm&&(!direct||k<0))){
            candidate="";frames=0;progress=0;hint=ready()?"armed":"show";return -1;
        }
        if(!candidate.equals(pose)){
            if(!verified){reset();hint="none";return -1;}
            candidate=pose;started=t;frames=0;
            if(!ready()){anchorX=x;anchorY=y;}
        }
        if(!ready()&&Math.hypot(anchorX-x,anchorY-y)>.12){reset();hint="moved";return -1;}
        frames++;hint=pose;
        int target=direct?(k==1?850:650):palm?400:350;
        progress=(int)Math.max(1,Math.min(99,(t-started)*100/target));
        if(t-started<target||frames<(direct?3:2))return -1;
        // A crop may contribute to a hold, never to the final two-hand check.
        if(!verified)return -1;
        if(palm){
            armed=t;hint="armed";candidate="";progress=100;
            return -1;
        }
        return fire(k,t);
    }
}
