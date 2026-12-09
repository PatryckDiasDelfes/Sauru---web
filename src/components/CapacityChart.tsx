export const CapacityChart = () => {
  const shift = 0;
  return (
    <div className="chart-area">
      <div className="y-labels"><span>400</span><span>300</span><span>200</span><span>100</span></div>
      <svg viewBox="0 0 660 220" preserveAspectRatio="none">
        {[20, 70, 120, 170, 220].map((y) => <line key={y} x1="0" x2="660" y1={y} y2={y} stroke="#E6E4DC" strokeWidth="1" />)}
        <line x1="0" x2="660" y1={122} y2={122} stroke="#8C9991" strokeDasharray="6 5" />
        <path d={`M0 ${178-shift} C55 ${170-shift},70 ${154-shift},125 ${160-shift} S210 ${135-shift},265 ${143-shift} S350 ${110-shift},405 ${120-shift} S490 ${86-shift},535 ${98-shift} S610 ${70-shift},660 ${78-shift}`} fill="none" stroke="#FF5F00" strokeWidth="3" />
        <path d="M0 185 C60 180,90 166,135 171 S220 151,275 155 S355 132,410 138 S500 114,550 120 S620 105,660 110 L660 142 C610 137,590 148,545 150 S465 166,410 165 S330 183,275 180 S190 199,130 194 S50 207,0 204Z" fill="#FF5F0012" />
        <circle cx="535" cy={98-shift} r="5" fill="#FF5F00" stroke="white" strokeWidth="3" />
      </svg>
      <div className="x-labels"><span>Mai</span><span>Jun</span><span>Jul</span><span>Ago</span><span>Set</span><span>Out</span><span>Nov</span></div>
    </div>
  );
};

