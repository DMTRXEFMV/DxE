package app.tactdeck.panel;

import android.graphics.Bitmap;
import java.util.Arrays;

/** On-device smoke test. All pixels are synthetic. No camera, Android permissions or screen capture. */
public class HandPreviewTest {
    private static void check(boolean ok){if(!ok)throw new AssertionError();}
    public static void main(String[] args){
        HandPreview renderer=new HandPreview();
        int tested=0;
        for(int height:new int[]{144,192})for(int zone=0;zone<3;zone++){
            int width=256;
            int[] pixels=new int[width*height];
            for(int i=0;i<20;i++){
                int color=0xff121410+i;
                Arrays.fill(pixels,color);
                boolean mark=(i&1)==0;
                Bitmap b=renderer.render(pixels,width,height,zone,mark?.5f:0f,.5f);
                check(b.isMutable()&&b.getWidth()==width&&b.getHeight()==height);
                check(b.getPixel(0,0)==color);
                check(b.getPixel(Math.round((.03f+zone*.20f)*width),height/2)!=color);
                check((b.getPixel(width/2+4,height/2)!=color)==mark);
                b.recycle();tested++;
            }
        }
        System.out.println("OK HandPreview: "+tested+" frames, three zones, marker on/off, 16:9 and 4:3");
    }
}
