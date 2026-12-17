package app.tactdeck.panel;
public class HandGateTest {
    static int pose(HandGate g,String label,long t){return g.step(label,.42f,.5f,t,false);}
    static void check(boolean b){if(!b)throw new AssertionError();}
    static HandGate armed(){
        HandGate g=new HandGate();
        for(int t=1000;t<=1400;t+=100)check(pose(g,"palm",t)<0);
        check(g.ready());return g;
    }
    public static void main(String[] args){
        int n=0;
        for(String p:new String[]{"v","fist","index","thumb"}){
            HandGate g=new HandGate();
            for(int t=100;t<2000;t+=100)check(pose(g,p,t)<0);
            g=armed();
            for(int t=1500;t<1900;t+=100)check(pose(g,p,t)<0);
            check(pose(g,p,1900)==n++);
            for(int t=1950;t<4700;t+=50)check(pose(g,p,t)<0);
            check(pose(g,"palm",4700)<0&&!g.ready());
            pose(g,"none",4800);pose(g,"none",5400);pose(g,"palm",5500);pose(g,"palm",5900);
            check(g.ready());
        }
        for(String denial:new String[]{"none","two","weak","wrong","zone","distance","blocked"}){
            HandGate g=armed();check(pose(g,denial,1600)<0&&!g.ready());
            check(pose(g,"fist",1800)<0&&pose(g,"fist",2300)<0);
        }
        HandGate g=armed();g.cancel(1500);check(pose(g,"v",1600)<0&&!g.ready());
        g=armed();check(g.step("v",.95f,.95f,1550,false)<0&&!g.ready());
        g=armed();check(pose(g,"v",3000)<0&&!g.ready());
        g=armed();for(int t=1500;t<3500;t+=100)pose(g,"other",t);
        check(pose(g,"fist",3500)<0&&!g.ready());
        g=new HandGate();for(int t=100;t<=1000;t+=100)check(g.step("v",.5f,.5f,t,true)<0);
        check(g.step("v",.5f,.5f,1100,true)==0);
        System.out.println("OK gesture arming, hold, timeout, touch, position, second hand, repeat guard and fast V");
    }
}
