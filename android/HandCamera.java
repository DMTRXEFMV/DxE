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
    private final Panel owner;
    private final WebView web;
    private final FrameLayout root;
    private final Handler ui=new Handler(Looper.getMainLooper());
    private final HandGate gate=new HandGate();
    private Worker active;
    private HandWindow preview;
    private final AwayGate absence=new AwayGate();
    private HandSettings.Calibration calibration;
    private volatile HandSettings cfg=gate.settings;
    private volatile boolean absent;
    private long pauseUntil;
    private int latency,span,departures,returns;
    private boolean haveFace;
    private long lastBuzz,lastAlert=-10000;
    private boolean resumeLive;
    private final Runnable resume=new Runnable(){
        public void run(){
            if(pauseUntil==0)return;
            if(active!=null||now()-beat>3300||!visible()||hot||
                owner.checkSelfPermission(android.Manifest.permission.CAMERA)!=PackageManager.PERMISSION_GRANTED){
                stop("off");return;
            }
            if(now()<pauseUntil){ui.postDelayed(this,800);return;}
            pauseUntil=0;resumeLive=true;begin();
        }
    };
    private long beat,touch=-10000,requested,touchedAt=-10000;
    private volatile boolean practice;
    private boolean right,direct,blocked,waiting,hot;
    private volatile int generation;
    private volatile boolean warm;
    private String context="";
    private int frames,detected,previews,crops;
    private long started;
    HandCamera(Panel owner,WebView web,FrameLayout root){
        this.owner=owner;this.web=web;this.root=root;
    }
    private static long now(){return SystemClock.elapsedRealtime();}
    boolean cameraActive(){return active!=null && pauseUntil==0;}
    String stats(){
        return "camera="+(pauseUntil>0?"paused":active==null?"off":practice?"practice":"live")+" frames="+frames+
            " recognitions="+detected+" elapsedMs="+(active==null?0:now()-started)+" previews="+previews+" crops="+crops+" latencyMs="+latency+" away="+absent+" departures="+departures+" returns="+returns;
    }
    // Only the gate state, age of absence, and monotonic sample number cross USB.
    private long nextPresence,lastSerial;
    private void presenceBeat(int value,int seconds,boolean urgent){
        long t=now();
        if(owner.isDestroyed()||(!urgent&&t<nextPresence))return;
        nextPresence=t+1100;lastSerial=Math.max(t,lastSerial+1);
        web.evaluateJavascript("window.tdPresence&&window.tdPresence("+lastSerial+","+value+","+seconds+")",null);
    }
    boolean touch(){
        boolean restore=absent;
        if(restore){away(false);presenceBeat(1,0,true);}
        absence.touch(now());
        touch=touchedAt=now();generation++;gate.cancel(touch);return restore;
    }
    private void away(boolean state){
        if(absent==state)return;
        if(state)departures++;else returns++;
        absent=state;generation++;gate.cancel(now());owner.dimForAbsence(state?cfg.dim:100);
        if(!owner.isDestroyed())web.evaluateJavascript("window.dxeAway&&window.dxeAway("+state+")",null);
    }
    void heat(boolean stop,boolean slow){
        warm=slow;hot=stop;if(stop&&(active!=null||pauseUntil>0))stop("heat");
    }
    void stop(String reason){
        waiting=false;generation++;ui.removeCallbacks(watch);
        pauseUntil=0;resumeLive=false;calibration=null;ui.removeCallbacks(resume);
        absence.reset();away(false);presenceBeat(0,0,true);
        if(active!=null){active.shutdown();active=null;}
        if(preview!=null){preview.setImageDrawable(null);root.removeView(preview);preview=null;}
        gate.cancel(now());notifyPage(reason,0,-1);
    }
    void suspend(){
        if(active!=null||pauseUntil>0)stop("off");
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
        long ms=Math.max(1,now()-started);
        if(!owner.isDestroyed())web.evaluateJavascript("window.dxeHand&&window.dxeHand('"+code+"',"+progress+","+command+","+
            (pauseUntil>0?3:active==null?0:practice?1:2)+","+gate.ready()+",{ms:"+latency+",fps:"+(frames*10000L/ms)+
            ",preview:"+(previews*10000L/ms)+",span:"+span+",target:"+gate.target+",face:"+haveFace+
            ",left:"+Math.max(0,pauseUntil-now())+"})",null);
    }
    boolean command(String arg){
        if("stop".equals(arg)){stop("off");return true;}
        if(arg.matches("ping3:[01][01]:[a-f0-9]{32}:[a-f0-9]{0,32}:[a-f0-9]{0,32}")){
            beat=now();
            if(!context.equals(arg)){generation++;gate.cancel(beat);context=arg;}
            blocked=arg.charAt(6)=='1';direct=arg.charAt(7)=='1';
            return true;
        }
        if(arg.equals("alert")&&visible()&&!absent&&!hot&&now()-lastAlert>=1800){
            lastAlert=now();
            try{((Vibrator)owner.getSystemService(Activity.VIBRATOR_SERVICE)).vibrate(VibrationEffect.createOneShot(65,VibrationEffect.DEFAULT_AMPLITUDE));}
            catch(RuntimeException ignored){}
            return true;
        }
        if(arg.equals("buzz")&&active!=null&&!practice&&!absent&&cfg.buzz&&lastBuzz>0&&now()-lastBuzz<2200){
            lastBuzz=0;
            try{((Vibrator)owner.getSystemService(Activity.VIBRATOR_SERVICE)).vibrate(VibrationEffect.createOneShot(38,VibrationEffect.DEFAULT_AMPLITUDE));}
            catch(RuntimeException ignored){}
            return true;
        }
        if(arg.startsWith("config:")&&(active==null||practice)&&pauseUntil==0){
            try{
                cfg=HandSettings.parse(arg.substring(7));gate.settings=cfg;
                if(preview!=null){preview.settings=cfg;preview.invalidate();}
                generation++;gate.cancel(now());return true;
            }catch(IllegalArgumentException ex){return false;}
        }
        // Physical interaction and an explicit choice on this phone are required on every start.
        if(now()-touch>1100||!visible()||now()-beat>3000||hot)return false;
        touch=-10000;
        if(arg.matches("pause:(5|15|60)")&&active!=null&&!practice){
            long until=now()+60000L*Integer.parseInt(arg.substring(6));
            stop("paused");pauseUntil=until;
            presenceBeat(0,0,true);ui.postDelayed(resume,800);notifyPage("paused",0,-1);return true;
        }
        if(pauseUntil>0)return false;
        if(arg.matches("quick:[01]")){
            if(!cfg.canStart(owner.checkSelfPermission(android.Manifest.permission.CAMERA)==PackageManager.PERMISSION_GRANTED,waiting,active!=null))return false;
            right=arg.charAt(6)=='1';calibration=null;resumeLive=true;begin();return true;
        }
        if(arg.equals("calibrate")&&active!=null&&practice){
            calibration=calibration==null?new HandSettings.Calibration():null;
            generation++;gate.cancel(now());notifyPage(calibration==null?"none":"calibrate",0,-1);
            return true;
        }
        if(arg.matches("train:[01][012]")){
            right=arg.charAt(6)=='1';calibration=null;
            if(active!=null&&practice){generation++;gate.cancel(now());return true;}
            if(active!=null)return false;
            if(owner.checkSelfPermission(android.Manifest.permission.CAMERA)!=PackageManager.PERMISSION_GRANTED){
                waiting=true;requested=now();
                owner.requestPermissions(new String[]{android.Manifest.permission.CAMERA},REQUEST);
            }else begin();
            return true;
        }
        if("live".equals(arg)&&active!=null&&practice&&frames>0&&(cfg.gestures||cfg.away>0)){
            calibration=null;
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
        frames=detected=previews=crops=latency=span=departures=returns=0;generation++;practice=!resumeLive;resumeLive=false;
        haveFace=false;lastBuzz=0;absence.reset();gate.clear(now());started=now();
        preview=new HandWindow(owner,cfg,()->{
            calibration=null;gate.cancel(now());generation++;sendRect(false);
        });
        if(!practice)preview.setVisibility(View.GONE);
        int width=web.getWidth(),height=web.getHeight();
        FrameLayout.LayoutParams p=new FrameLayout.LayoutParams((int)(width*.448),(int)(height*.565));
        p.leftMargin=(int)(width*.038);p.topMargin=(int)(height*.19);
        root.addView(preview,p);
        active=new Worker(owner.getWindowManager().getDefaultDisplay().getRotation()*90);
        active.launch();ui.postDelayed(watch,450);notifyPage(practice?"starting":"live",0,-1);
    }
    private void sendRect(boolean auto){
        if(preview!=null)preview.invalidate();
        web.evaluateJavascript("window.dxeRect&&window.dxeRect(["+cfg.rect()+"],"+auto+")",null);
    }
    private void accept(Worker source,HandModel.Result r,long at,int gen,Boolean face){
        if(active!=source||now()-beat>3200||!visible()||hot)return;
        if(gen!=generation||at<=touchedAt||now()-at>830)return;
        if(face!=null){
            haveFace=face;
            if(!practice&&cfg.away>0){
                boolean changed=absence.update(face,at,cfg.away);
                if(changed)away(absence.away);
                presenceBeat(!absence.seen?0:absence.away?2:1,absence.missingSeconds(at),changed);
                if(changed)return;
            }
        }
        if(r==null||absent){
            if(!practice)notifyPage(absent?"away":"presence",0,-1);
            return;
        }
        frames++;
        span=Math.round(r.span*1000);
        if(!r.full)crops++;
        source.marker=r;source.markerTime=at;
        String pose=r.pose;
        if(calibration!=null&&practice){
            source.due=0;
            if(r.full&&right==r.right&&calibration.add(HandGate.index(pose),r.x,r.y,r.span)){
                calibration.apply(cfg);calibration=null;sendRect(true);gate.cancel(now());notifyPage("calibrated",0,-1);
            }else notifyPage(right!=r.right&&HandGate.index(pose)>=0?"calWrong":"calibrate",0,-1);
            return;
        }
        if(!pose.equals("none")&&!pose.equals("two")&&!pose.equals("weak")&&!pose.equals("distance")){
            if(!cfg.contains(r.x,r.y))pose="zone";
            else if(span<cfg.min||span>cfg.max)pose="distance";
            else if(right!=r.right)pose="wrong";
        }
        if(blocked&&!practice)pose="blocked";
        int command=gate.step(pose,r.x,r.y,at,direct,r.full);
        if(command>=0){
            detected++;latency=(int)(gate.elapsed+now()-at);
            if(!practice)lastBuzz=now();
        }
        source.due=gate.due;
        notifyPage(gate.hint,gate.progress,command);
    }
    private final class Worker extends HandlerThread implements Camera.PreviewCallback {
        private final HandlerThread analysis=new HandlerThread("DxE-Inference");
        private Handler worker,infer;
        private volatile boolean busy,showing;
        private volatile HandModel.Result marker;
        private volatile long markerTime;
        private long nextPreview;
        private int lastGeneration=-1;
        private Camera cam;
        private SurfaceTexture texture;
        private HandModel model;
        private final AtomicBoolean closed=new AtomicBoolean();
        private long next;
        private final int rotation;
        private volatile long due;
        private long nextFace;
        private Presence presence;
        Worker(int rotation){super("DxE-Camera");this.rotation=rotation;}
        void launch(){
            analysis.start();infer=new Handler(analysis.getLooper());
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
                    cam.setPreviewCallbackWithBuffer(this);
                    for(int i=0;i<3;i++)cam.addCallbackBuffer(new byte[size.width*size.height*3/2]);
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
                int gen=generation;
                if(practice&&!showing&&at>=nextPreview){
                    nextPreview=at+(warm?250:75);
                    HandModel.Result point=at-markerTime<750?marker:null;
                    Bitmap image=thumbnail(data,point);
                    showing=true;
                    ui.post(()->{
                        try{
                            if(active==this&&practice&&preview!=null&&generation==gen&&now()-at<300){
                                preview.setImageBitmap(image);previews++;
                            }
                        }finally{showing=false;}
                    });
                }
                // One in-flight analysis. While busy, return every other buffer immediately.
                if(!busy&&at>=next){
                    long deadline=lastGeneration==gen&&!warm?due:0;
                    if(HandGate.waitFull(deadline,at)){c.addCallbackBuffer(data);return;}
                    boolean follow=HandGate.track(deadline,at);
                    boolean hands=practice||(!absent&&cfg.gestures);
                    boolean face=cfg.away>0&&at>=nextFace&&(deadline==0||!hands);
                    if(!hands&&!face){c.addCallbackBuffer(data);return;}
                    if(face)nextFace=at+(warm?1250:absent?320:720);
                    lastGeneration=gen;
                    next=at+(warm?550:hands?90:275);
                    busy=true;
                    if(infer.post(()->analyse(data,at,gen,follow,hands,face)))return;
                    busy=false;
                }
                if(!closed.get())c.addCallbackBuffer(data);
            }catch(RuntimeException|OutOfMemoryError e){error("unavailable");}
        }
        private void analyse(byte[] data,long at,int gen,boolean follow,boolean hands,boolean face){
            try{
                if(closed.get())return;
                model.frame=data;
                if(face&&presence==null)presence=new Presence(HandModel.read(owner.getAssets().open("blaze_face_short_range.tflite")));
                Boolean seen=face?presence.visible(model):null;
                HandModel.Result r=hands?model.detect(at,follow):null;
                if(!closed.get())ui.post(()->{
                    try{accept(this,r,at,gen,seen);}finally{busy=false;}
                });
            }catch(Exception|LinkageError|OutOfMemoryError ex){error("unavailable");}
            finally{
                model.frame=null;
                if(!closed.get())worker.post(()->{
                    if(!closed.get())try{cam.addCallbackBuffer(data);}catch(RuntimeException e){error("unavailable");}
                });
            }
        }
        private final HandPreview renderer=new HandPreview();
        private int[] pixels;
        private Bitmap thumbnail(byte[] data,HandModel.Result r){
            int w=256,h=w*model.height/model.width;
            if(pixels==null)pixels=new int[w*h];
            for(int y=0;y<h;y++)for(int x=0;x<w;x++)
                pixels[y*w+x]=HandModel.sample(data,model.width,model.height,model.flip,x*model.width/w,y*model.height/h);
            return renderer.render(pixels,w,h,-1,r==null?0:r.x,r==null?0:r.y);
        }
        void shutdown(){
            if(!closed.compareAndSet(false,true))return;
            worker.post(()->{
                if(cam!=null){
                    try{cam.setPreviewCallbackWithBuffer(null);cam.stopPreview();}catch(RuntimeException ignored){}
                    try{cam.release();}catch(RuntimeException ignored){}
                }
                if(texture!=null)texture.release();
                // Close TFLite only after its last read of the NV21 buffer.
                infer.post(()->{
                    if(model!=null)model.close();
                    if(presence!=null)presence.close();
                    analysis.quitSafely();
                });
                quitSafely();
            });
        }
    }
}
