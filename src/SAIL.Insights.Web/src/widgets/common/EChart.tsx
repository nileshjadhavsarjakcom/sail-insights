import * as echarts from 'echarts'
import { useEffect, useRef } from 'react'

/** Minimal Apache ECharts wrapper that resizes with its grid cell. */
export function EChart({ option, onClick }: { option: echarts.EChartsOption; onClick?: (params: echarts.ECElementEvent) => void }) {
  const ref = useRef<HTMLDivElement>(null)
  const chart = useRef<echarts.ECharts | null>(null)

  useEffect(() => {
    if (!ref.current) return
    chart.current = echarts.init(ref.current)
    const observer = new ResizeObserver(() => chart.current?.resize())
    observer.observe(ref.current)
    return () => {
      observer.disconnect()
      chart.current?.dispose()
      chart.current = null
    }
  }, [])

  useEffect(() => {
    chart.current?.setOption(option, true)
  }, [option])

  useEffect(() => {
    const c = chart.current
    if (!c || !onClick) return
    c.on('click', onClick)
    return () => {
      c.off('click', onClick)
    }
  }, [onClick])

  return <div ref={ref} style={{ width: '100%', height: '100%', minHeight: 160 }} />
}
