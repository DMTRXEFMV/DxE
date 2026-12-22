package app.tactdeck.panel;

/** No dimming until someone has actually been seen. Require consecutive samples on return. */
final class AwayGate {
    boolean away,seen;
    private long since=-1,last=-1;
    private int hits;
    void reset(){away=seen=false;since=last=-1;hits=0;}
    void touch(long t){away=false;since=t;hits=0;}
    int missingSeconds(long t){
        return since<0||!seen?0:(int)Math.max(0,Math.min(86400,(t-since)/1000));
    }
    boolean update(boolean face,long t,int delay){
        boolean was=away;
        if(delay<=0){reset();return was;}
        if(t<=last)return false;
        if(last>=0&&t-last>4500){hits=0;since=-1;}
        last=t;
        if(face){
            since=-1;
            if(++hits>=2){seen=true;away=false;}
        }else{
            hits=0;
            if(since<0)since=t;
            if(seen&&t-since>=delay*1000L)away=true;
        }
        return away!=was;
    }
}
