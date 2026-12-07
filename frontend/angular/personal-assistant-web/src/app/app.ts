import { Component, inject, OnInit } from '@angular/core'
import { Title } from '@angular/platform-browser'
import { ActivatedRoute, NavigationEnd, Router, RouterOutlet } from '@angular/router'
import { provideFlatpickrDefaults } from 'angularx-flatpickr'
import { filter, map, mergeMap } from 'rxjs/operators'
import { WakeUpService } from '@core/services/wake-up.service'

@Component({
  selector: 'app-root',
  imports: [RouterOutlet],
  templateUrl: './app.html',

  styles: `
    .wake-up {
      animation: wake-up-in 0.2s ease-in 0.6s both;
    }
    @keyframes wake-up-in {
      from {
        opacity: 0;
      }
    }
  `,
  providers: [provideFlatpickrDefaults()],
})
export class App implements OnInit {
  private titleService = inject(Title)
  private router = inject(Router)
  private activatedRoute = inject(ActivatedRoute)
  readonly wakeUp = inject(WakeUpService)

  ngOnInit(): void {
    this.wakeUp.check()

    this.router.events
      .pipe(
        filter((event) => event instanceof NavigationEnd),
        map(() => {
          let route = this.activatedRoute
          while (route.firstChild) {
            route = route.firstChild
          }
          return route
        }),
        mergeMap((route) => route.data)
      )
      .subscribe((data) => {
        if (data['title']) {
          this.titleService.setTitle(data['title'] + ' | Personal Assistant')
        }
      })
  }
}
