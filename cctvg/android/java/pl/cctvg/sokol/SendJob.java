package pl.cctvg.sokol;

import android.app.job.JobInfo;
import android.app.job.JobParameters;
import android.app.job.JobScheduler;
import android.app.job.JobService;
import android.content.ComponentName;
import android.content.Context;
import android.net.NetworkCapabilities;
import android.net.NetworkRequest;
import android.os.Build;
import android.os.SystemClock;
import pl.cctvg.sokol.core.Engine;

/** Dosyła SOS, zgłoszenia i wiadomości, gdy aplikacja jest zamknięta. System budzi ją, gdy wróci sieć, także po restarcie telefonu. */
public class SendJob extends JobService {
    static final int ID = 8;
    private volatile boolean stopped;

    /** Dowolna sieć, także Wi-Fi sztabu bez internetu. */
    static JobInfo.Builder network(JobInfo.Builder b) {
        if (Build.VERSION.SDK_INT >= 28) {
            return b.setRequiredNetwork(new NetworkRequest.Builder().removeCapability(NetworkCapabilities.NET_CAPABILITY_NOT_VPN).build());
        }
        return b.setRequiredNetworkType(JobInfo.NETWORK_TYPE_ANY);
    }

    static void schedule(Context context) {
        JobScheduler js = (JobScheduler) context.getSystemService(Context.JOB_SCHEDULER_SERVICE);
        if (js.getPendingJob(ID) != null) {
            return;
        }
        for (int hurry = Build.VERSION.SDK_INT >= 31 ? 1 : 0; hurry >= 0; hurry--) {
            try {
                JobInfo.Builder b = network(new JobInfo.Builder(ID, new ComponentName(context, SendJob.class)).setPersisted(true).setBackoffCriteria(30000L, JobInfo.BACKOFF_POLICY_LINEAR));
                if (hurry == 1) {
                    b.setExpedited(true);
                }
                if (js.schedule(b.build()) == JobScheduler.RESULT_SUCCESS) {
                    return;
                }
            } catch (RuntimeException e) {
                // limit zadań pilnych: spróbuj zwykłego
            }
        }
    }

    @Override
    public boolean onStartJob(final JobParameters params) {
        this.stopped = false;
        new Thread(new Runnable() {
            @Override
            public void run() {
                boolean again = true;
                try {
                    Engine engine = Core.get(SendJob.this);
                    long end = SystemClock.elapsedRealtime() + (Build.VERSION.SDK_INT >= 31 ? 50000 : 240000);
                    while (true) {
                        engine.sosNow();
                        engine.sync();
                        if (!Core.visible) {
                            Alerts.show(SendJob.this, engine.takeEvents());
                            Core.tellBroken(SendJob.this);
                        }
                        again = engine.hasPending() || engine.sosState() != 0;
                        if (!again || SendJob.this.stopped || SystemClock.elapsedRealtime() > end) {
                            break;
                        }
                        Thread.sleep(3000L);
                    }
                } catch (Throwable th) {
                    // zadanie wróci samo
                }
                if (!SendJob.this.stopped) {
                    SendJob.this.jobFinished(params, again);
                }
            }
        }).start();
        return true;
    }

    @Override
    public boolean onStopJob(JobParameters params) {
        this.stopped = true;
        return true;
    }
}
