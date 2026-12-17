package app.tactdeck.panel;

import android.app.*;
import android.content.pm.PackageManager;
import android.graphics.*;
import android.hardware.Camera;
import android.os.*;
import android.view.*;
import android.webkit.WebView;
import android.widget.*;
import java.util.concurrent.atomic.AtomicBoolean;

/** Single front-camera session. Preview pixels never enter WebView or the USB protocol. */
@SuppressWarnings("deprecation")
final class HandCamera {
    static final int REQUEST=211;
    private final Activity owner;
    private final WebView web;
    private final FrameLayout root;
    private final Handler ui=new Handler(Looper.getMainLooper());
    private final HandGate gate=new HandGate();
    private Worker active;
    private ImageView preview;
    private long beat,touch=-10000,requested,touchedAt=-10000;
    private volatile boolean practice;
    private boolean right,fast,blocked,waiting,hot;
    private int zone=1;
    private volatile int generation;
    private volatile boolean warm;
    private String context="";
    private int frames,detected;
    private long started;
    HandCamera(Activity owner,WebView web,FrameLayout root){
        this.owner=owner;this.web=web;this.root=root;
    }
    private static long now(){return SystemClock.elapsedRealtime();}
    String stats(){
        return "camera="+(active==null?"off":practice?"practice":"live")+" frames="+frames+
            " recognitions="+detected+" elapsedMs="+(active==null?0:now()-started);
    }
    void touch(){
        touch=touchedAt=now();generation++;gate.cancel(touch);
    }
    void heat(boolean stop,boolean slow){
        warm=slow;hot=stop;if(stop&&active!=null)stop("heat");
    }
    void stop(String reason){
        waiting=false;generation++;ui.removeCallbacks(watch);
        if(active!=null){active.shutdown();active=null;}
        if(preview!=null){preview.setImageDrawable(null);root.removeView(preview);preview=null;}
        gate.cancel(now());notifyPage(reason,0,-1);
    }
    void suspend(){
        if(active!=null)stop("off");
    }
    private final Runnable watch=new Runnable(){public void run(){
        if(active==null)return;
        if(now()-beat>3300||!visible()){stop("off");return;}
        ui.postDelayed(this,450);
    }};
    private boolean visible(){
        return owner.hasWindowFocus()&&web.isShown()&&!owner.isFinishing()&&!owner.isDestroyed()&&
            ((PowerManager)owner.getSystemService(Activity.POWER_SERVICE)).isInteractive()&&
            !((KeyguardManager)owner.getSystemService(Activity.KEYGUARD_SERVICE)).isKeyguardLocked();
    }
    private void notifyPage(String code,int progress,int command){
        if(!owner.isDestroyed())web.evaluateJavascript("window.dxeHand&&window.dxeHand('"+code+"',"+progress+","+command+","+
            (active==null?0:practice?1:2)+","+gate.ready()+")",null);
    }
    boolean command(String arg){
        if("stop".equals(arg)){stop("off");return true;}
        if(arg.matches("ping:[01][01]:[a-f0-9]{32}:[a-f0-9]{0,32}")){
            beat=now();
            if(!context.equals(arg)){generation++;gate.cancel(beat);context=arg;}
            blocked=arg.charAt(5)=='1';fast=arg.charAt(6)=='1';
            return true;
        }
        // Physical interaction and an explicit choice on this phone are required on every start.
        if(now()-touch>1100||!visible()||now()-beat>3000||hot)return false;
        touch=-10000;
        if(arg.matches("train:[01][012]")){
            right=arg.charAt(6)=='1';zone=arg.charAt(7)-'0';
            if(active!=null&&practice){generation++;gate.cancel(now());return true;}
            if(active!=null)return false;
            if(owner.checkSelfPermission(android.Manifest.permission.CAMERA)!=PackageManager.PERMISSION_GRANTED){
                waiting=true;requested=now();
                owner.requestPermissions(new String[]{android.Manifest.permission.CAMERA},REQUEST);
            }else begin();
            return true;
        }
        if("live".equals(arg)&&active!=null&&practice&&frames>0){
            practice=false;preview.setImageDrawable(null);preview.setVisibility(View.GONE);
            generation++;gate.cancel(now());notifyPage("live",0,-1);return true;
        }
        return false;
    }
    void permission(boolean granted){
        if(!waiting)return;
        waiting=false;
        if(!granted){stop("denied");return;}
        ui.postDelayed(()->{
            if(now()-requested<60000&&now()-beat<3100&&visible()&&!hot&&active==null)begin();
            else stop("retry");
        },500);
    }
    private void begin(){
        frames=detected=0;generation++;practice=true;gate.cancel(now());started=now();
        preview=new ImageView(owner);preview.setScaleType(ImageView.ScaleType.FIT_CENTER);
        int width=web.getWidth(),height=web.getHeight();
        FrameLayout.LayoutParams p=new FrameLayout.LayoutParams((int)(width*.38),(int)(height*.52));
        p.leftMargin=(int)(width*.071);p.topMargin=(int)(height*.24);
        root.addView(preview,p);
        active=new Worker(owner.getWindowManager().getDefaultDisplay().getRotation()*90);
        active.launch();ui.postDelayed(watch,450);notifyPage("starting",0,-1);
    }
    private void accept(Worker source,HandModel.Result r,Bitmap image,long at,int gen){
        if(active!=source||now()-beat>3200||!visible()||hot)return;
        if(gen!=generation||at<=touchedAt||now()-at>830)return;
        frames++;
        if(image!=null&&practice){
            Canvas c=new Canvas(image);Paint pen=new Paint(Paint.ANTI_ALIAS_FLAG);
            pen.setColor(0xffd1fb62);pen.setStyle(Paint.Style.STROKE);pen.setStrokeWidth(2);
            c.drawRect((.03f+zone*.20f)*image.getWidth(),.085f*image.getHeight(),(.57f+zone*.20f)*image.getWidth(),.84f*image.getHeight(),pen);
            if(r.x>0)c.drawCircle(r.x*image.getWidth(),r.y*image.getHeight(),4,pen);
            preview.setImageBitmap(image);
        }
        String pose=r.pose;
        if(!pose.equals("none")&&!pose.equals("two")&&!pose.equals("weak")&&!pose.equals("distance")){
            if(r.y<.085f||r.y>.84f||r.x<.03f+zone*.20f||r.x>.57f+zone*.20f)pose="zone";
            else if(right!=r.right)pose="wrong";
        }
        if(blocked&&!practice)pose="blocked";
        int command=gate.step(pose,r.x,r.y,at,fast);
        if(command>=0)detected++;
        source.tracking=gate.ready()||gate.progress>0;
        notifyPage(gate.hint,gate.progress,command);
    }
    private final class Worker extends HandlerThread implements Camera.PreviewCallback {
        private Handler worker;
        private Camera cam;
        private SurfaceTexture texture;
        private HandModel model;
        private final AtomicBoolean closed=new AtomicBoolean();
        private long next;
        private final int rotation;
        private volatile boolean tracking;
        Worker(int rotation){super("DxE-Hand",android.os.Process.THREAD_PRIORITY_BACKGROUND);this.rotation=rotation;}
        void launch(){
            start();worker=new Handler(getLooper());worker.post(()->{
                try{
                    int id=-1;Camera.CameraInfo info=new Camera.CameraInfo();
                    for(int i=0;i<Camera.getNumberOfCameras();i++){
                        Camera.getCameraInfo(i,info);
                        if(info.facing==Camera.CameraInfo.CAMERA_FACING_FRONT){id=i;break;}
                    }
                    if(id<0){error("unavailable");return;}
                    model=new HandModel(HandModel.read(owner.getAssets().open("palm_detection_lite.tflite")),
                        HandModel.read(owner.getAssets().open("hand_landmark_lite.tflite")));
                    if(closed.get())return;
                    cam=Camera.open(id);
                    cam.setErrorCallback((v,c)->error("unavailable"));
                    Camera.Parameters params=cam.getParameters();
                    Camera.Size size=null;
                    for(Camera.Size s:params.getSupportedPreviewSizes()){
                        if(size==null||Math.abs(s.width-640)<Math.abs(size.width-640)||
                           s.width==size.width&&s.height>size.height)size=s;
                    }
                    if(size==null){error("unavailable");return;}
                    if(closed.get())return;
                    params.setPreviewSize(size.width,size.height);params.setPreviewFormat(ImageFormat.NV21);
                    cam.setParameters(params);
                    model.width=size.width;model.height=size.height;model.flip=(info.orientation+rotation)%360==180;
                    texture=new SurfaceTexture(false);cam.setPreviewTexture(texture);
                    cam.setPreviewCallbackWithBuffer(this);cam.addCallbackBuffer(new byte[size.width*size.height*3/2]);
                    cam.startPreview();
                }catch(Exception|LinkageError|OutOfMemoryError ex){error("unavailable");}
            });
        }
        private void error(String reason){ui.post(()->{if(active==this)HandCamera.this.stop(reason);});}
        @Override public void onPreviewFrame(byte[] data,Camera c){
            if(closed.get())return;
            try{
                long at=now();
                if(data==null){error("unavailable");return;}
                if(at>=next){
                    int gen=generation;
                    next=at+(warm?550:tracking?100:255);
                    model.frame=data;HandModel.Result r=model.detect();
                    Bitmap image=practice?thumbnail():null;model.frame=null;
                    if(!closed.get())ui.post(()->accept(this,r,image,at,gen));
                }
                if(!closed.get())c.addCallbackBuffer(data);
            }catch(RuntimeException|OutOfMemoryError e){error("unavailable");}
        }
        private Bitmap thumbnail(){
            int w=256,h=w*model.height/model.width;int[] pixels=new int[w*h];
            for(int y=0;y<h;y++)for(int x=0;x<w;x++)pixels[y*w+x]=model.pixel(x*model.width/w,y*model.height/h);
            return Bitmap.createBitmap(pixels,w,h,Bitmap.Config.ARGB_8888);
        }
        void shutdown(){
            if(!closed.compareAndSet(false,true))return;
            worker.post(()->{
                if(cam!=null){
                    try{cam.setPreviewCallbackWithBuffer(null);cam.stopPreview();}catch(RuntimeException ignored){}
                    try{cam.release();}catch(RuntimeException ignored){}
                }
                if(texture!=null)texture.release();
                if(model!=null)model.close();
                quitSafely();
            });
        }
    }
}
