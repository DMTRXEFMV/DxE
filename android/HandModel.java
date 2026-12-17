package app.tactdeck.panel;

import java.io.*;
import java.util.*;
import java.nio.*;
import org.tensorflow.lite.Interpreter;

/** CPU-only inference on one landscape, mirrored frame. No frame queue or file output. */
final class HandModel implements AutoCloseable {
    private final Interpreter palm,landmarks;
    private final ByteBuffer bb=ByteBuffer.allocateDirect(2016*18*4).order(ByteOrder.nativeOrder());
    private final ByteBuffer sb=ByteBuffer.allocateDirect(2016*4).order(ByteOrder.nativeOrder());
    private final FloatBuffer boxes=bb.asFloatBuffer(),scores=sb.asFloatBuffer();
    private final float[][] joints=new float[1][63],presence=new float[1][1],side=new float[1][1];
    private final Map<Integer,Object> palms=new HashMap<>(),points=new HashMap<>();
    private final float[] anchorX=new float[2016],anchorY=new float[2016];
    private final float[] rgb=new float[224*224*3];
    private final ByteBuffer input=ByteBuffer.allocateDirect(rgb.length*4).order(ByteOrder.nativeOrder());
    private final FloatBuffer floats=input.asFloatBuffer();
    int width,height;
    boolean flip;
    byte[] frame;
    int[] test;
    static final class Result {
        String pose="none";
        float x,y,confidence,hand,span;
        boolean right,full=true;
    }
    // Only the geometry of a confirmed crop survives a frame.
    private float centerX,centerY,cropSize,lastX,lastY,lastSpan;
    private double angle;
    private String tracked;
    private boolean lastRight;
    private long scanned;
    private int reused;
    static ByteBuffer read(InputStream raw) throws IOException {
        try(InputStream s=raw;ByteArrayOutputStream o=new ByteArrayOutputStream()){
            byte[] buf=new byte[32768];int n;
            while((n=s.read(buf))!=-1)o.write(buf,0,n);
            ByteBuffer b=ByteBuffer.allocateDirect(o.size()).order(ByteOrder.nativeOrder());
            b.put(o.toByteArray());b.rewind();return b;
        }
    }
    HandModel(ByteBuffer first,ByteBuffer second){
        Interpreter.Options opts=new Interpreter.Options().setNumThreads(2).setUseXNNPACK(true);
        palm=new Interpreter(first,opts);
        try{landmarks=new Interpreter(second,opts);}catch(Throwable e){palm.close();throw e;}
        palms.put(0,bb);palms.put(1,sb);
        points.put(0,joints);points.put(1,presence);points.put(2,side);
        int i=0;
        for(int grid:new int[]{24,12})for(int y=0;y<grid;y++)for(int x=0;x<grid;x++)
            for(int j=0;j<(grid==24?2:6);j++){
                anchorX[i]=(x+.5f)/grid;anchorY[i++]=(y+.5f)/grid;
            }
    }
    public void close(){palm.close();landmarks.close();frame=null;test=null;}
    private static int clamp(int x){return x<0?0:Math.min(x,255);}
    int pixel(int x,int y){
        if(x<0||y<0||x>=width||y>=height)return 0xff000000;
        if(test!=null)return test[y*width+x];
        return sample(frame,width,height,flip,x,y);
    }
    static int sample(byte[] frame,int width,int height,boolean flip,int x,int y){
        if(flip)y=height-1-y;else x=width-1-x;
        int offset=width*height+(y>>1)*width+(x&~1);
        int l=298*((frame[y*width+x]&255)-16),v=(frame[offset]&255)-128,u=(frame[offset+1]&255)-128;
        return 0xff000000|(clamp((l+409*v+128)>>8)<<16)|(clamp((l-100*u-208*v+128)>>8)<<8)|clamp((l+516*u+128)>>8);
    }
    private void run(Interpreter net,Map<Integer,Object> output,int dim,float cx,float cy,float size,double angle){
        float a=(float)(size*Math.cos(angle)/dim),b=(float)(size*Math.sin(angle)/dim);
        int k=0;
        for(int y=0;y<dim;y++){
            float u=(.5f-dim*.5f),v=y+u,xx=cx+a*u-b*v,yy=cy+b*u+a*v;
            for(int x=0;x<dim;x++,xx+=a,yy+=b){
                int c=pixel((int)xx,(int)yy);
                rgb[k++]=((c>>16)&255)/255f;rgb[k++]=((c>>8)&255)/255f;rgb[k++]=(c&255)/255f;
            }
        }
        floats.rewind();floats.put(rgb,0,k);input.rewind();input.limit(k*4);
        net.runForMultipleInputsOutputs(new Object[]{input.slice().order(ByteOrder.nativeOrder())},output);
    }
    Result detect(){return detect(0,false);}
    Result detect(long at,boolean follow){
        if(follow&&tracked!=null&&at>=scanned&&at-scanned<550&&reused<3){
            Result r=new Result();r.full=false;r.x=lastX;r.y=lastY;r.span=lastSpan;
            infer(r,centerX,centerY,cropSize,angle);
            reused++;
            if(!tracked.equals(r.pose)||lastRight!=r.right){
                tracked=null;r.pose="weak";
            }
            return r;
        }
        tracked=null;
        Result r=new Result();float edge=Math.max(width,height),step=edge/192f;
        bb.clear();sb.clear();run(palm,palms,192,width/2f,height/2f,edge,0);
        int best=-1;float logit=.62f;
        for(int i=0;i<2016;i++)if(scores.get(i)>logit){logit=scores.get(i);best=i;}
        if(best<0)return r;
        float[] p=new float[18];boxes.position(best*18);boxes.get(p);
        float x=anchorX[best]+p[0]/192f,y=anchorY[best]+p[1]/192f;
        float size=Math.max(p[2],p[3])*step;
        r.x=.5f+(x-.5f)*edge/width;r.y=.5f+(y-.5f)*edge/height;r.span=size/height;
        if(r.span<.079f||r.span>.68f){r.pose="distance";return r;}
        for(int i=0;i<2016;i++)if(i!=best&&scores.get(i)>.24f){
            int k=i*18;
            float dx=x-anchorX[i]-boxes.get(k)/192f,dy=y-anchorY[i]-boxes.get(k+1)/192f;
            if((dx*dx+dy*dy)*edge*edge>.52f*size*size){r.pose="two";return r;}
        }
        // Rotate the crop around the wrist–middle MCP axis, with extra room for fingertips.
        double theta=Math.atan2(p[9]-p[5],p[8]-p[4])+Math.PI/2;
        float cx=r.x*width+(float)Math.sin(theta)*.5f*p[3]*step;
        float cy=r.y*height-(float)Math.cos(theta)*.5f*p[3]*step;
        infer(r,cx,cy,2.6f*size,theta);
        if("v".equals(r.pose)||"thumb".equals(r.pose)||"fist".equals(r.pose)||"index".equals(r.pose)||"palm".equals(r.pose)){
            scanned=at;reused=0;
            lastX=r.x;lastY=r.y;lastSpan=r.span;lastRight=r.right;tracked=r.pose;
            centerX=cx;centerY=cy;cropSize=2.6f*size;angle=theta;
        }
        return r;
    }
    private void infer(Result r,float cx,float cy,float size,double theta){
        run(landmarks,points,224,cx,cy,size,theta);
        r.confidence=presence[0][0];r.hand=side[0][0];r.right=r.hand<.5f; // Model uses the unmirrored convention.
        if(r.confidence<.76f||Math.abs(r.hand-.5f)<.17f){r.pose="weak";return;}
        r.pose=classify(joints[0],theta);
    }
    private static float dist(float[] a,int i,int j){
        float x=a[3*i]-a[3*j],y=a[3*i+1]-a[3*j+1];
        return (float)Math.sqrt(x*x+y*y);
    }
    private static boolean raised(float[] a,int tip,int joint,double theta){
        double x=a[tip*3]-a[joint*3],y=a[tip*3+1]-a[joint*3+1];
        return x*Math.sin(theta)+y*Math.cos(theta)<-.62*Math.hypot(x,y);
    }
    static String classify(float[] a,double theta){
        float scale=dist(a,0,9);
        if(scale<16)return "weak";
        int up=0,down=0;
        for(int k=0;k<4;k++){
            int t=8+4*k;float ratio=dist(a,t,0)/Math.max(1,dist(a,t-2,0));
            if(ratio>1.13f&&dist(a,t,t-3)>.56f*scale)up|=1<<k;
            else if(ratio<1.01f||dist(a,t,t-3)<.38f*scale)down|=1<<k;
        }
        if(up==15&&dist(a,4,5)>.49f*scale&&raised(a,12,0,theta))return "palm";
        if(up==3&&down==12&&dist(a,8,12)>.42f*scale&&raised(a,8,5,theta)&&raised(a,12,9,theta))return "v";
        if(up==1&&down==14&&raised(a,8,5,theta))return "index";
        if(down==15){
            if(dist(a,4,5)>.64f*scale&&dist(a,4,2)>.55f*scale&&raised(a,4,2,theta))return "thumb";
            if(dist(a,4,5)<.63f*scale)return "fist";
        }
        return "other";
    }
}
