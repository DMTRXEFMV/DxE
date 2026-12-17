package app.tactdeck.panel;
import android.graphics.Bitmap;
import android.graphics.BitmapFactory;
import java.io.File;
import java.io.FileInputStream;

/** Device test with local fixtures only. No camera, actuator or connection to a Windows host. */
public class HandSequenceTest {
    private static void run(HandModel model,String file,int expected){
        Bitmap b=BitmapFactory.decodeFile(file);
        if(b==null)throw new IllegalArgumentException("Missing test image: "+file);
        int w=model.width=b.getWidth(),h=model.height=b.getHeight();
        model.test=new int[w*h];
        b.getPixels(model.test,0,w,0,0,w,h);
        b.recycle();

        HandGate gate=new HandGate();
        boolean follow=false;
        int commands=0,crops=0;
        for(long t=1000;t<=3600;t+=250){
            HandModel.Result r=model.detect(t,follow);
            int command=gate.step(r.pose,r.x,r.y,t,true,r.full);
            if(!r.full)crops++;
            if(command>=0){
                if(command!=expected||!r.full)throw new AssertionError(file+" unexpected command "+command);
                commands++;
            }
            follow=gate.progress>0&&gate.progress<99;
        }
        if(commands!=(expected<0?0:1)||expected>=0&&crops==0)
            throw new AssertionError(file+" commands="+commands+" crops="+crops);
        System.out.println("OK "+file+" commands="+commands+" crops="+crops);
    }
    public static void main(String[] args) throws Exception {
        System.load(new File("libtensorflowlite_jni.so").getAbsolutePath());
        try(HandModel m=new HandModel(HandModel.read(new FileInputStream("palm_detection_lite.tflite")),
                HandModel.read(new FileInputStream("hand_landmark_lite.tflite")))){
            run(m,"victory.jpg",0);
            run(m,"fist.jpg",1);
            run(m,"pointing_up.jpg",2);
            run(m,"thumb_up.jpg",3);
            run(m,"woman_hands.jpg",-1);
            run(m,"cats_and_dogs.jpg",-1);
        }
    }
}
