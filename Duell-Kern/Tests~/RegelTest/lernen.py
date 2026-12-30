import numpy as np,glob,sys,os
d=sys.argv[1]
N=["turn","lp","lplog","hand","mons","atk","top","hidden","set","lasting","effects","reach","extra"]
def load(k):
    A=[]; o=0
    for f in sorted(glob.glob(d+'/'+k+'*.csv')):
        a=np.loadtxt(f,delimiter=',',ndmin=2); a[:,0]+=o; o+=10**6; A.append(a)
    return np.vstack(A)
def fit(X,y,w,l2):
    b=np.zeros(X.shape[1])
    for _ in range(30):
        p=1/(1+np.exp(-X@b)); g=X.T@(w*(p-y))+l2*b; H=(X*(w*p*(1-p))[:,None]).T@X+l2*np.eye(len(b)); s=np.linalg.solve(H,g); b-=s
        if abs(s).max()<1e-6: break
    return b
for k in 'eg':
    a=load(k); g=a[:,0]; y=a[:,1]; X=a[:,2:]; u,c=np.unique(g,return_counts=True); w=1/c[np.searchsorted(u,g)]
    t=np.isin(g,u[::5]); sd=X.std(0)+1e-9
    b=fit(X[~t]/sd,y[~t],w[~t],3)/sd; p=1/(1+np.exp(-X[t]@b)); old=np.array([.1,.1,.5,.35,.25,.25,.2,.1,.2,.2,.1,.5,.1]); q=1/(1+np.exp(-X[t]@old))
    L=lambda p:-np.mean(np.log(np.where(y[t]==1,p,1-p).clip(1e-6)))
    print(k,len(u),len(a),'Fehler neu %.4f alt %.4f, richtig %.3f / %.3f'%(L(p),L(q),np.mean((p>.5)==y[t]),np.mean((q>.5)==y[t])))
    print(' '.join(f'{n}:{v:.3f}' for n,v in zip(N,fit(X/sd,y,w,3)/sd)))
