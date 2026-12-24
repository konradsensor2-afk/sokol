package pl.cctvg.sokol;

import android.app.job.JobInfo;
import android.app.job.JobParameters;
import android.app.job.JobScheduler;
import android.app.job.JobService;
import android.content.ComponentName;
import android.content.Context;
import java.util.Iterator;
import pl.cctvg.sokol.core.Engine;

/* loaded from: classes.dex */
public class CheckJob extends JobService {
    static final int ID = 7;

    static void schedule(Context context, boolean z) {
        JobScheduler jobScheduler = (JobScheduler) context.getSystemService("jobscheduler");
        if (!z) {
            jobScheduler.cancel(ID);
            return;
        }
        Iterator<JobInfo> it = jobScheduler.getAllPendingJobs().iterator();
        while (it.hasNext()) {
            if (it.next().getId() == ID) {
                return;
            }
        }
        jobScheduler.schedule(SendJob.network(new JobInfo.Builder(ID, new ComponentName(context, (Class<?>) CheckJob.class)).setPeriodic(900000L).setPersisted(true)).build());
    }

    @Override // android.app.job.JobService
    public boolean onStartJob(final JobParameters jobParameters) {
        new Thread(new Runnable() { // from class: pl.cctvg.sokol.CheckJob.1
            @Override // java.lang.Runnable
            public void run() {
                try {
                    Engine engine = Core.get(CheckJob.this);
                    engine.sync();
                    if (!Core.visible) {
                        Alerts.show(CheckJob.this, engine.takeEvents());
                        Core.tellBroken(CheckJob.this);
                    }
                    if (engine.hasPending()) {
                        SendJob.schedule(CheckJob.this);
                    }
                    if (!engine.needsCheck()) {
                        schedule(CheckJob.this, false);
                    }
                } catch (Throwable th) {
                    // następna próba za 15 minut
                } finally {
                    CheckJob.this.jobFinished(jobParameters, false);
                }
            }
        }).start();
        return true;
    }

    @Override // android.app.job.JobService
    public boolean onStopJob(JobParameters jobParameters) {
        return true;
    }
}
