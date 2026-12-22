import numpy as np
from pathlib import Path
import math
def build():
    N=6144
    M=2560
    if all(Path(path).exists() and Path(path).stat().st_size == count * 4
           for path,count in [("lens.dat", N*M), ("infinity.dat", N)]): return
    # Schwarzschild geodesic in units of Schwarzschild radius; nonuniform impact grid near the light ring.
    q=np.arange(N,dtype=np.float64)/(N-1)
    bc=math.sqrt(27/4)
    b=bc+np.where(q<.32,-bc*(np.maximum(0,.32-q)/.32)**1.5,26.0*(np.maximum(0,q-.32)/.68)**1.72)
    b[0]=.0001
    u=np.zeros(N);v=1/b
    theta=np.zeros(N)+np.pi
    data=np.zeros((M,N),dtype='f4')
    h=math.pi*3.1/(M-1)
    def f(U):
        return U*(1.5*U-1.)
    for i in range(1,M):
        k1=f(u)
        k2=f(u+h*.5*v)
        k3=f(u+h*.5*(v+h*.5*k1))
        k4=f(u+h*(v+h*.5*k2))
        t=u+h*(v+h*(k1+k2+k3)/6.)
        v+=h*(k1+2*k2+2*k3+k4)/6.
        hit1=(t<0)&(u>0)
        theta[hit1]=(i-1+u[hit1]/(u[hit1]-t[hit1]))*h
        over=(t>1.3)|(t<0.)
        v[over]=0
        u=np.clip(t,0,1.3)
        data[i]=u
    data.tofile("lens.dat")
    theta.astype('f4').tofile("infinity.dat")
    print("Computed",data.shape,theta.min(),theta.max(),flush=True)
if __name__=="__main__":build()
