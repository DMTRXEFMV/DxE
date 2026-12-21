package app.tactdeck.panel;

/** Values are in the mirrored preview coordinate system, independent of the screen and camera size. */
final class HandSettings {
    int left=230,top=85,right=770,bottom=840,min=79,max=680;
    int[] hold={300,500,350,350};
    int repeat=800,empty=300,motion=120,away=0,dim=65;
    boolean buzz=true,gestures=true;
    static HandSettings parse(String data){
        String[] parts=data.split(",",-1);
        if(parts.length!=17)throw new IllegalArgumentException();
        int[] v=new int[17];
        for(int i=0;i<v.length;i++){
            if(!parts[i].matches("[0-9]{1,6}"))throw new IllegalArgumentException();
            v[i]=Integer.parseInt(parts[i]);
        }
        HandSettings s=new HandSettings();
        s.left=v[0];s.top=v[1];s.right=v[2];s.bottom=v[3];s.min=v[4];s.max=v[5];
        if(s.left+160>s.right||s.top+160>s.bottom||s.right>1000||s.bottom>1000||
           s.min<79||s.min+40>s.max||s.max>680)throw new IllegalArgumentException();
        for(int i=0;i<4;i++){
            int h=v[6+i];if(h<200||h>2000||h%50!=0)throw new IllegalArgumentException();
            s.hold[i]=h;
        }
        s.repeat=v[10];s.empty=v[11];s.motion=v[12];s.away=v[13];s.dim=v[14];s.buzz=v[15]==1;s.gestures=v[16]==1;
        if(s.repeat<500||s.repeat>3000||s.empty<150||s.empty>1500||s.motion<50||s.motion>250||
           (s.away!=0&&(s.away<5||s.away>600))||s.dim<15||s.dim>90||v[15]>1||v[16]>1)
            throw new IllegalArgumentException();
        return s;
    }
    boolean canStart(boolean permission,boolean waiting,boolean active){
        return permission&&!waiting&&!active&&(gestures||away>0);
    }
    boolean contains(float x,float y){return x*1000>=left&&x*1000<=right&&y*1000>=top&&y*1000<=bottom;}
    String rect(){return left+","+top+","+right+","+bottom;}
    static int limit(int n,int a,int b){return Math.max(a,Math.min(n,b));}
    void drag(int corner,int x,int y,int width,int height){
        if(corner==0){
            left=limit(x,0,1000-width);top=limit(y,0,1000-height);right=left+width;bottom=top+height;
        }else{
            if((corner&1)!=0)left=limit(x,0,right-160);else right=limit(x,left+160,1000);
            if((corner&2)!=0)top=limit(y,0,bottom-160);else bottom=limit(y,top+160,1000);
        }
    }
    static final class Calibration {
        int count,lowX=1000,highX,lowY=1000,highY,poses;
        boolean add(int pose,float x,float y,float span){
            if(pose<0||pose>3||span<.079f||span>.68f)return false;
            int dx=(int)Math.max(130,span*490),dy=(int)Math.max(175,span*680);
            int u=Math.round(x*1000),v=Math.round(y*1000);
            lowX=Math.min(lowX,u-dx);highX=Math.max(highX,u+dx);
            lowY=Math.min(lowY,v-dy);highY=Math.max(highY,v+dy);
            poses|=1<<pose;return ++count>=6&&Integer.bitCount(poses)>=2;
        }
        void apply(HandSettings s){
            s.left=limit(lowX,0,840);s.top=limit(lowY,0,840);
            s.right=limit(highX,s.left+160,1000);s.bottom=limit(highY,s.top+160,1000);
        }
    }
}
