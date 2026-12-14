import { bookingModule } from './Booking'
import { equipmentModule } from './Equipment'
import { financeModule } from './Finance'
import { operationsModule } from './Operations'
import { salesModule } from './Sales'
import type { ApplicationModule } from './types'

const modules: ApplicationModule[] = [salesModule, bookingModule, operationsModule, financeModule, equipmentModule]

const fallback = (key: string): ApplicationModule => ({ key, accent: '#595959', emoji: '📊', tagline: '' })

export const getModule = (key: string): ApplicationModule => modules.find((m) => m.key === key) ?? fallback(key)
