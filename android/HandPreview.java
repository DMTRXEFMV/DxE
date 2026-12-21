package app.tactdeck.panel;
import android.graphics.Bitmap;
import android.graphics.Canvas;
import android.graphics.Paint;

/** A single worker owns the pixels until the completed image goes to the UI. */
final class HandPreview {
    private final Paint pen=new Paint(Paint.ANTI_ALIAS_FLAG);
    HandPreview(){
        pen.setColor(0xffd1fb62);
        pen.setStyle(Paint.Style.STROKE);
        pen.setStrokeWidth(2);
    }
    Bitmap render(int[] pixels,int w,int h,int zone,float x,float y){
        // The createBitmap(int[], ...) overload returns an immutable bitmap.
        Bitmap image=Bitmap.createBitmap(w,h,Bitmap.Config.ARGB_8888);
        image.setPixels(pixels,0,w,0,0,w,h);
        Canvas canvas=new Canvas(image);
        if(zone>=0)canvas.drawRect((.03f+zone*.20f)*w,.085f*h,(.57f+zone*.20f)*w,.84f*h,pen);
        if(x>0)canvas.drawCircle(x*w,y*h,4,pen);
        return image;
    }
}
