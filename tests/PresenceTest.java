package app.tactdeck.panel;
import android.graphics.*;
import java.io.*;

/** A public test portrait and negative fixtures only. Does not open any camera. */
public class PresenceTest {
    public static void main(String[] args) throws Exception{
        System.load(new File("libtensorflowlite_jni.so").getAbsolutePath());
        try(HandModel m=new HandModel(HandModel.read(new FileInputStream("palm_detection_lite.tflite")),
              HandModel.read(new FileInputStream("hand_landmark_lite.tflite")));
            Presence p=new Presence(HandModel.read(new FileInputStream("blaze_face_short_range.tflite")))){
            for(String file:new String[]{"portrait.jpg","cats_and_dogs.jpg","fist.jpg"}){
                Bitmap b=BitmapFactory.decodeFile(file);
                int w=m.width=b.getWidth(),h=m.height=b.getHeight();
                m.test=new int[w*h];b.getPixels(m.test,0,w,0,0,w,h);b.recycle();
                long start=System.nanoTime();
                for(int i=0;i<8;i++)if(p.visible(m)!=file.equals("portrait.jpg"))throw new AssertionError(file);
                System.out.println("OK "+file+" ms="+((System.nanoTime()-start)/8000000));
            }
        }
    }
}
