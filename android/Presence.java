package app.tactdeck.panel;
import java.nio.*;
import java.util.*;
import org.tensorflow.lite.Interpreter;

/** Local BlazeFace presence only. No boxes, identity or image data cross the camera boundary. */
final class Presence implements AutoCloseable {
    private final Interpreter net;
    private final ByteBuffer input=ByteBuffer.allocateDirect(128*128*3*4).order(ByteOrder.nativeOrder());
    private final ByteBuffer scores=ByteBuffer.allocateDirect(896*4).order(ByteOrder.nativeOrder());
    private final float[] values=new float[128*128*3];
    private final Map<Integer,Object> output=new HashMap<>();
    Presence(ByteBuffer bytes){
        net=new Interpreter(bytes,new Interpreter.Options().setNumThreads(1).setUseXNNPACK(true));
        output.put(1,scores);
    }
    boolean visible(HandModel camera){
        int w=camera.width,h=camera.height,k=0;float scale=Math.max(w,h)/128f;
        for(int y=0;y<128;y++)for(int x=0;x<128;x++){
            int ix=(int)((x-63.5f)*scale+w*.5f),iy=(int)((y-63.5f)*scale+h*.5f);
            int c=camera.pixel(ix,iy);
            values[k++]=((c>>16)&255)/127.5f-1;
            values[k++]=((c>>8)&255)/127.5f-1;
            values[k++]=(c&255)/127.5f-1;
        }
        input.rewind();input.asFloatBuffer().put(values);scores.clear();
        net.runForMultipleInputsOutputs(new Object[]{input},output);
        for(int i=0;i<896;i++)if(scores.getFloat(i*4)>.42f)return true;
        return false;
    }
    public void close(){net.close();}
}
