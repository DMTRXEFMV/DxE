package app.tactdeck.panel;

import android.content.Context;
import android.graphics.*;
import android.view.MotionEvent;
import android.widget.ImageView;

/** Handles use the same normalized bounds as inference, excluding FIT_CENTER letterboxing. */
final class HandWindow extends ImageView {
    interface Change { void end(); }
    private final Paint p=new Paint(Paint.ANTI_ALIAS_FLAG);
    private final RectF area=new RectF();
    private final Change change;
    private int corner=-1,ox,oy,width,height;
    private final float unit;
    HandSettings settings;
    HandWindow(Context c,HandSettings s,Change done){
        super(c);settings=s;change=done;
        unit=getResources().getDisplayMetrics().density;
        setScaleType(ScaleType.FIT_CENTER);setClickable(true);
    }
    private float px(int x){return area.left+x*area.width()/1000;}
    private float py(int y){return area.top+y*area.height()/1000;}
    @Override protected void onDraw(Canvas canvas){
        super.onDraw(canvas);
        if(getDrawable()==null)return;
        area.set(getDrawable().getBounds());getImageMatrix().mapRect(area);
        float l=px(settings.left),t=py(settings.top),r=px(settings.right),b=py(settings.bottom);
        p.setColor(0x9a03060b);p.setStyle(Paint.Style.FILL);
        canvas.drawRect(area.left,area.top,area.right,t,p);canvas.drawRect(area.left,b,area.right,area.bottom,p);
        canvas.drawRect(area.left,t,l,b,p);canvas.drawRect(r,t,area.right,b,p);
        p.setColor(0xffd1fb62);p.setStyle(Paint.Style.STROKE);p.setStrokeWidth(unit*1.6f);
        canvas.drawRoundRect(l,t,r,b,4*unit,4*unit,p);p.setStyle(Paint.Style.FILL);
        for(int i=0;i<4;i++)canvas.drawCircle((i&1)==0?l:r,(i&2)==0?t:b,5*unit,p);
    }
    @Override public boolean onTouchEvent(MotionEvent e){
        if(area.isEmpty())return true;
        int x=Math.round((e.getX()-area.left)*1000/area.width()),y=Math.round((e.getY()-area.top)*1000/area.height());
        HandSettings s=settings;
        switch(e.getActionMasked()){
        case MotionEvent.ACTION_DOWN:
            corner=-1;
            int edgeX=Math.abs(x-s.left)<Math.abs(x-s.right)?1:0,edgeY=Math.abs(y-s.top)<Math.abs(y-s.bottom)?2:0;
            int cx=edgeX==1?s.left:s.right,cy=edgeY==2?s.top:s.bottom;
            if(Math.hypot(e.getX()-px(cx),e.getY()-py(cy))<18*unit){
                corner=4|edgeX|edgeY;ox=x-cx;oy=y-cy;
            }else if(s.contains(x*.001f,y*.001f)){corner=0;ox=x-s.left;oy=y-s.top;}
            width=s.right-s.left;height=s.bottom-s.top;break;
        case MotionEvent.ACTION_MOVE:
            if(corner>=0){s.drag(corner,x-ox,y-oy,width,height);invalidate();}
            break;
        case MotionEvent.ACTION_UP:
        case MotionEvent.ACTION_CANCEL:
            if(corner>=0)change.end();
            corner=-1;break;
        }
        return true;
    }
}
